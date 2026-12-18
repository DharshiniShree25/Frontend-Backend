package com.scadnav.qr;

import android.app.Activity;
import com.google.mlkit.vision.codescanner.GmsBarcodeScanner;
import com.google.mlkit.vision.codescanner.GmsBarcodeScannerOptions;
import com.google.mlkit.vision.codescanner.GmsBarcodeScanning;
import com.google.mlkit.vision.barcode.common.Barcode;
import java.lang.reflect.Method;

/** Uses Google Play services' consent-based QR UI; no camera permission is requested by SCAD NAV. */
public final class ScadNavQR {
    private ScadNavQR() { }

    public static void scan(Activity activity) {
        if (activity == null) {
            sendError("Unable to open the QR scanner.");
            return;
        }
        try {
            GmsBarcodeScannerOptions options = new GmsBarcodeScannerOptions.Builder()
                    .setBarcodeFormats(Barcode.FORMAT_QR_CODE)
                    .enableAutoZoom()
                    .build();
            GmsBarcodeScanner scanner = GmsBarcodeScanning.getClient(activity, options);
            scanner.startScan()
                    .addOnSuccessListener(barcode -> {
                        String value = barcode != null ? barcode.getRawValue() : null;
                        sendUnity("OnQrScanned", value == null ? "" : value);
                    })
                    .addOnCanceledListener(() -> sendUnity("OnQrScanError", "QR scan cancelled."))
                    .addOnFailureListener(error -> sendError("Google Play services QR scanner is unavailable on this device."));
        } catch (Exception error) {
            sendError("Google Play services QR scanner is unavailable on this device.");
        }
    }

    private static void sendError(String message) {
        sendUnity("OnQrScanError", message);
    }

    private static void sendUnity(String method, String value) {
        try {
            Class<?> player = Class.forName("com.unity3d.player.UnityPlayer");
            Method send = player.getMethod("UnitySendMessage", String.class, String.class, String.class);
            send.invoke(null, "SCAD NAV App", method, value);
        } catch (Exception ignored) { }
    }
}

