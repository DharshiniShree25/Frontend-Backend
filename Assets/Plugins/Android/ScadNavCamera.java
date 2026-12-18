package com.scadnav.camera;

import android.app.Activity;
import android.content.Context;
import android.graphics.ImageFormat;
import android.hardware.camera2.CameraAccessException;
import android.hardware.camera2.CameraCaptureSession;
import android.hardware.camera2.CameraCharacteristics;
import android.hardware.camera2.CameraDevice;
import android.hardware.camera2.CameraManager;
import android.hardware.camera2.CaptureRequest;
import android.hardware.camera2.params.StreamConfigurationMap;
import android.media.Image;
import android.media.ImageReader;
import android.os.Handler;
import android.os.HandlerThread;
import android.util.Log;
import android.util.Size;
import android.view.Surface;

import java.nio.ByteBuffer;
import java.util.Arrays;

/**
 * SCAD NAV rear-camera bridge (Camera2).
 *
 * Opens the first LENS_FACING_BACK camera, streams YUV_420_888 frames through an ImageReader and
 * repacks each frame into one of three output buffers laid out as:
 *   [ Y plane: width*height bytes ][ interleaved U,V: (width/2)*(height/2)*2 bytes ]
 * The output buffers are direct ByteBuffers that wrap memory owned by Unity (NativeArray, via
 * AndroidJNI.NewDirectByteBuffer), so Unity uploads frames to textures with no JNI array copies and
 * no garbage. A YUV->RGB shader converts on the GPU. Torch is controlled on the same capture session, so the
 * flashlight works while the preview is running.
 *
 * Every public method is safe to call from Unity's main thread.
 */
public class ScadNavCamera {
    public static final int STATE_IDLE = 0;
    public static final int STATE_OPENING = 1;
    public static final int STATE_RUNNING = 2;
    public static final int STATE_ERROR = 3;

    private static final String TAG = "ScadNavCamera";
    private static final int BUFFER_COUNT = 3;

    private final Context context;
    private final Object lock = new Object();

    private HandlerThread thread;
    private Handler handler;
    private CameraDevice device;
    private CameraCaptureSession session;
    private ImageReader reader;
    private CaptureRequest.Builder requestBuilder;

    private volatile int state = STATE_IDLE;
    private volatile String error = "";
    private volatile boolean torchOn = false;
    private boolean torchSupported = false;
    private boolean afContinuous = false;
    private int width;
    private int height;
    private int sensorOrientation = 90;

    private final ByteBuffer[] buffers = new ByteBuffer[BUFFER_COUNT];
    private int latest = -1;
    private int reading = -1;
    private long frameSeq = 0;

    private byte[] uRow = new byte[0];
    private byte[] vRow = new byte[0];
    private byte[] uvOut = new byte[0];

    public ScadNavCamera(Activity activity) {
        this.context = activity.getApplicationContext();
    }

    // ------------------------------------------------------------------ lifecycle

    /** Starts opening the rear camera asynchronously. Returns false if it failed immediately. */
    public boolean start(int targetWidth, int targetHeight) {
        stop();
        state = STATE_OPENING;
        error = "";
        try {
            CameraManager manager = (CameraManager) context.getSystemService(Context.CAMERA_SERVICE);
            if (manager == null) {
                fail("Camera service unavailable.");
                return false;
            }
            String cameraId = null;
            for (String id : manager.getCameraIdList()) {
                CameraCharacteristics c = manager.getCameraCharacteristics(id);
                Integer facing = c.get(CameraCharacteristics.LENS_FACING);
                if (facing != null && facing == CameraCharacteristics.LENS_FACING_BACK) {
                    cameraId = id;
                    break;
                }
            }
            if (cameraId == null) {
                fail("No rear camera was found on this device.");
                return false;
            }
            CameraCharacteristics ch = manager.getCameraCharacteristics(cameraId);
            Integer so = ch.get(CameraCharacteristics.SENSOR_ORIENTATION);
            sensorOrientation = so != null ? so : 90;
            Boolean flash = ch.get(CameraCharacteristics.FLASH_INFO_AVAILABLE);
            torchSupported = flash != null && flash;
            int[] afModes = ch.get(CameraCharacteristics.CONTROL_AF_AVAILABLE_MODES);
            afContinuous = false;
            if (afModes != null) {
                for (int m : afModes) {
                    if (m == CaptureRequest.CONTROL_AF_MODE_CONTINUOUS_VIDEO) afContinuous = true;
                }
            }
            StreamConfigurationMap map = ch.get(CameraCharacteristics.SCALER_STREAM_CONFIGURATION_MAP);
            if (map == null) {
                fail("Camera stream configuration unavailable.");
                return false;
            }
            Size size = chooseSize(map.getOutputSizes(ImageFormat.YUV_420_888), targetWidth, targetHeight);
            if (size == null) {
                fail("No supported preview size.");
                return false;
            }
            width = size.getWidth();
            height = size.getHeight();

            synchronized (lock) {
                for (int i = 0; i < BUFFER_COUNT; i++) buffers[i] = null;   // provided by Unity via setOutputBuffer
                latest = -1;
                reading = -1;
                frameSeq = 0;
            }

            thread = new HandlerThread("ScadNavCamera");
            thread.start();
            handler = new Handler(thread.getLooper());

            reader = ImageReader.newInstance(width, height, ImageFormat.YUV_420_888, 3);
            reader.setOnImageAvailableListener(new ImageReader.OnImageAvailableListener() {
                @Override
                public void onImageAvailable(ImageReader r) {
                    onImage(r);
                }
            }, handler);

            manager.openCamera(cameraId, new CameraDevice.StateCallback() {
                @Override
                public void onOpened(CameraDevice camera) {
                    if (state != STATE_OPENING) {   // stopped while opening
                        camera.close();
                        return;
                    }
                    device = camera;
                    createSession();
                }

                @Override
                public void onDisconnected(CameraDevice camera) {
                    camera.close();
                    if (device == camera) device = null;
                    fail("The camera was disconnected or is in use by another app.");
                }

                @Override
                public void onError(CameraDevice camera, int code) {
                    camera.close();
                    if (device == camera) device = null;
                    fail(describeError(code));
                }
            }, handler);
            return true;
        } catch (SecurityException e) {
            fail("Camera permission has not been granted.");
        } catch (CameraAccessException e) {
            fail("Camera unavailable: " + e.getMessage());
        } catch (Exception e) {
            fail("Camera failed to start: " + e);
        }
        return false;
    }

    private void createSession() {
        try {
            Surface surface = reader.getSurface();
            requestBuilder = device.createCaptureRequest(CameraDevice.TEMPLATE_PREVIEW);
            requestBuilder.addTarget(surface);
            requestBuilder.set(CaptureRequest.CONTROL_MODE, CaptureRequest.CONTROL_MODE_AUTO);
            requestBuilder.set(CaptureRequest.CONTROL_AE_MODE, CaptureRequest.CONTROL_AE_MODE_ON);
            if (afContinuous) {
                requestBuilder.set(CaptureRequest.CONTROL_AF_MODE, CaptureRequest.CONTROL_AF_MODE_CONTINUOUS_VIDEO);
            }
            requestBuilder.set(CaptureRequest.FLASH_MODE,
                    torchOn && torchSupported ? CaptureRequest.FLASH_MODE_TORCH : CaptureRequest.FLASH_MODE_OFF);

            device.createCaptureSession(Arrays.asList(surface), new CameraCaptureSession.StateCallback() {
                @Override
                public void onConfigured(CameraCaptureSession s) {
                    if (device == null || state != STATE_OPENING) {
                        s.close();
                        return;
                    }
                    session = s;
                    try {
                        s.setRepeatingRequest(requestBuilder.build(), null, handler);
                        state = STATE_RUNNING;
                    } catch (Exception e) {
                        fail("Could not start the camera preview: " + e.getMessage());
                    }
                }

                @Override
                public void onConfigureFailed(CameraCaptureSession s) {
                    fail("Could not configure the camera preview.");
                }
            }, handler);
        } catch (Exception e) {
            fail("Could not create the camera session: " + e.getMessage());
        }
    }

    /** Stops the preview and releases the camera device. Safe to call repeatedly. */
    public void stop() {
        boolean wasActive = state == STATE_OPENING || state == STATE_RUNNING;
        state = STATE_IDLE;
        try {
            if (session != null) {
                try { session.stopRepeating(); } catch (Exception ignored) { }
                session.close();
            }
        } catch (Exception e) {
            Log.w(TAG, "session close: " + e);
        }
        session = null;
        try {
            if (device != null) device.close();
        } catch (Exception e) {
            Log.w(TAG, "device close: " + e);
        }
        device = null;
        try {
            if (reader != null) reader.close();
        } catch (Exception e) {
            Log.w(TAG, "reader close: " + e);
        }
        reader = null;
        if (thread != null) {
            thread.quitSafely();
            try {
                // Wait for any in-flight frame copy so Unity can safely free the output buffers.
                thread.join(1000);
            } catch (InterruptedException ignored) {
                Thread.currentThread().interrupt();
            }
            thread = null;
            handler = null;
        }
        synchronized (lock) {
            for (int i = 0; i < BUFFER_COUNT; i++) buffers[i] = null;
            latest = -1;
            reading = -1;
        }
        if (wasActive) Log.i(TAG, "camera released");
    }

    // ------------------------------------------------------------------ frames

    private void onImage(ImageReader r) {
        Image img = null;
        try {
            img = r.acquireLatestImage();
            if (img == null) return;
            int target;
            synchronized (lock) {
                target = pickWriteBuffer();
            }
            ByteBuffer dst;
            synchronized (lock) {
                dst = buffers[target];
            }
            if (dst == null || dst.capacity() < getFrameBytes()) return;
            dst.clear();
            Image.Plane[] planes = img.getPlanes();
            copyY(planes[0], dst);
            copyUV(planes[1], planes[2], dst);
            synchronized (lock) {
                latest = target;
                frameSeq++;
            }
        } catch (Exception e) {
            // reader closed during stop(), or a malformed frame: drop it
        } finally {
            if (img != null) img.close();
        }
    }

    private int pickWriteBuffer() {
        for (int i = 0; i < BUFFER_COUNT; i++) {
            if (i != latest && i != reading) return i;
        }
        return latest == 0 ? 1 : 0;
    }

    private void copyY(Image.Plane plane, ByteBuffer dst) {
        ByteBuffer src = plane.getBuffer().duplicate();
        int rowStride = plane.getRowStride();
        if (rowStride == width && src.capacity() >= width * height) {
            src.limit(width * height);
            src.position(0);
            dst.put(src);
            return;
        }
        for (int y = 0; y < height; y++) {
            int off = y * rowStride;
            src.limit(src.capacity());
            src.position(off);
            src.limit(Math.min(off + width, src.capacity()));
            dst.put(src);
        }
    }

    private void copyUV(Image.Plane uPlane, Image.Plane vPlane, ByteBuffer dst) {
        ByteBuffer u = uPlane.getBuffer().duplicate();
        ByteBuffer v = vPlane.getBuffer().duplicate();
        int rowStride = uPlane.getRowStride();
        int pixelStride = uPlane.getPixelStride();
        int vRowStride = vPlane.getRowStride();
        int vPixelStride = vPlane.getPixelStride();
        int cw = width / 2;
        int chh = height / 2;
        if (uRow.length < rowStride) uRow = new byte[rowStride];
        if (vRow.length < vRowStride) vRow = new byte[vRowStride];
        if (uvOut.length < cw * 2) uvOut = new byte[cw * 2];
        for (int y = 0; y < chh; y++) {
            int uOff = y * rowStride;
            int vOff = y * vRowStride;
            int uLen = Math.min(rowStride, u.capacity() - uOff);
            int vLen = Math.min(vRowStride, v.capacity() - vOff);
            if (uLen <= 0 || vLen <= 0) break;
            u.limit(u.capacity());
            u.position(uOff);
            u.get(uRow, 0, uLen);
            v.limit(v.capacity());
            v.position(vOff);
            v.get(vRow, 0, vLen);
            for (int x = 0; x < cw; x++) {
                int ui = x * pixelStride;
                int vi = x * vPixelStride;
                uvOut[2 * x] = ui < uLen ? uRow[ui] : (byte) 128;
                uvOut[2 * x + 1] = vi < vLen ? vRow[vi] : (byte) 128;
            }
            dst.put(uvOut, 0, cw * 2);
        }
    }

    /** Marks the latest complete frame as being read by Unity and returns its buffer index (-1 if none). */
    public int lockLatest() {
        synchronized (lock) {
            reading = latest;
            return latest;
        }
    }

    public void unlock() {
        synchronized (lock) {
            reading = -1;
        }
    }

    /** Unity hands over a direct ByteBuffer (wrapping its own native memory) for each frame slot. */
    public void setOutputBuffer(int index, ByteBuffer buffer) {
        if (index < 0 || index >= BUFFER_COUNT) return;
        synchronized (lock) {
            buffers[index] = buffer;
        }
    }

    /** Bytes per packed frame: Y plane + interleaved UV plane. */
    public int getFrameBytes() {
        return width * height + (width / 2) * (height / 2) * 2;
    }

    public long getFrameSeq() {
        synchronized (lock) {
            return frameSeq;
        }
    }

    // ------------------------------------------------------------------ torch

    /** Turns the torch on/off on the running session. Returns false when the device has no flash unit. */
    public boolean setTorch(final boolean on) {
        if (!torchSupported) return false;
        torchOn = on;
        final Handler h = handler;
        if (h == null) return true;
        h.post(new Runnable() {
            @Override
            public void run() {
                try {
                    if (session != null && requestBuilder != null && state == STATE_RUNNING) {
                        requestBuilder.set(CaptureRequest.FLASH_MODE,
                                on ? CaptureRequest.FLASH_MODE_TORCH : CaptureRequest.FLASH_MODE_OFF);
                        session.setRepeatingRequest(requestBuilder.build(), null, h);
                    }
                } catch (Exception e) {
                    Log.w(TAG, "torch: " + e);
                }
            }
        });
        return true;
    }

    // ------------------------------------------------------------------ getters

    public int getState() { return state; }
    public String getError() { return error; }
    public int getWidth() { return width; }
    public int getHeight() { return height; }
    public int getSensorOrientation() { return sensorOrientation; }
    public boolean isTorchSupported() { return torchSupported; }
    public boolean isTorchOn() { return torchOn; }

    // ------------------------------------------------------------------ helpers

    private void fail(String message) {
        error = message;
        state = STATE_ERROR;
        Log.w(TAG, message);
    }

    private static String describeError(int code) {
        switch (code) {
            case CameraDevice.StateCallback.ERROR_CAMERA_IN_USE:
                return "The camera is already in use by another app.";
            case CameraDevice.StateCallback.ERROR_MAX_CAMERAS_IN_USE:
                return "Too many cameras are open. Close other camera apps and retry.";
            case CameraDevice.StateCallback.ERROR_CAMERA_DISABLED:
                return "The camera is disabled by a device policy.";
            case CameraDevice.StateCallback.ERROR_CAMERA_DEVICE:
                return "The camera device encountered a fatal error.";
            case CameraDevice.StateCallback.ERROR_CAMERA_SERVICE:
                return "The camera service encountered an error. Restart the app and retry.";
            default:
                return "Camera error (" + code + ").";
        }
    }

    /** Picks the size closest to the target, preferring the target aspect ratio and even dimensions. */
    private static Size chooseSize(Size[] sizes, int targetW, int targetH) {
        if (sizes == null || sizes.length == 0) return null;
        float targetAspect = (float) targetW / targetH;
        long targetArea = (long) targetW * targetH;
        Size best = null;
        double bestScore = Double.MAX_VALUE;
        for (Size s : sizes) {
            int w = s.getWidth();
            int h = s.getHeight();
            if ((w & 1) != 0 || (h & 1) != 0) continue;
            if (w > 1920 || h > 1088) continue;
            float aspect = (float) w / h;
            double aspectPenalty = Math.abs(aspect - targetAspect) * 4.0;
            double areaPenalty = Math.abs(Math.log((double) w * h / targetArea));
            double score = aspectPenalty + areaPenalty;
            if (score < bestScore) {
                bestScore = score;
                best = s;
            }
        }
        if (best == null) best = sizes[sizes.length - 1];
        return best;
    }
}
