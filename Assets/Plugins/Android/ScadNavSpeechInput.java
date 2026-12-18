package com.scadnav.voice;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;
import android.speech.RecognitionListener;
import android.speech.RecognizerIntent;
import android.speech.SpeechRecognizer;
import com.unity3d.player.UnityPlayer;
import java.util.ArrayList;
import java.util.Locale;

/** Android speech-to-text bridge used only after the user taps Hopper's microphone. */
public final class ScadNavSpeechInput {
    private static SpeechRecognizer recognizer;
    private static String targetObject;
    private static String callbackMethod;
    private ScadNavSpeechInput() { }

    public static void listen(final Activity activity, final String target, final String callback, final String languageTag) {
        if (activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                stopOnUiThread(); targetObject = target; callbackMethod = callback;
                if (!SpeechRecognizer.isRecognitionAvailable(activity)) { notifyUnity("__ERROR__:unavailable"); return; }
                recognizer = SpeechRecognizer.createSpeechRecognizer(activity);
                recognizer.setRecognitionListener(new RecognitionListener() {
                    @Override public void onReadyForSpeech(Bundle params) { }
                    @Override public void onBeginningOfSpeech() { }
                    @Override public void onRmsChanged(float rmsdB) { }
                    @Override public void onBufferReceived(byte[] buffer) { }
                    @Override public void onEndOfSpeech() { }
                    @Override public void onPartialResults(Bundle partialResults) { }
                    @Override public void onEvent(int eventType, Bundle params) { }
                    @Override public void onError(int error) { notifyUnity("__ERROR__:" + error); stopOnUiThread(); }
                    @Override public void onResults(Bundle results) {
                        ArrayList<String> matches = results.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION);
                        if (matches != null && !matches.isEmpty()) notifyUnity(matches.get(0));
                        else notifyUnity("__ERROR__:no_match");
                        stopOnUiThread();
                    }
                });
                String locale = languageTag == null ? Locale.getDefault().toLanguageTag() : languageTag;
                Intent intent = new Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH);
                intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM);
                intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE, locale);
                intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE_PREFERENCE, locale);
                intent.putExtra(RecognizerIntent.EXTRA_MAX_RESULTS, 1);
                intent.putExtra(RecognizerIntent.EXTRA_PREFER_OFFLINE, true);
                recognizer.startListening(intent);
            }
        });
    }

    public static void stop() {
        final Activity activity = UnityPlayer.currentActivity;
        if (activity != null) activity.runOnUiThread(new Runnable() {
            @Override public void run() { stopOnUiThread(); }
        });
    }
    private static void notifyUnity(String message) {
        if (targetObject != null && callbackMethod != null) UnityPlayer.UnitySendMessage(targetObject, callbackMethod, message == null ? "" : message);
    }
    private static void stopOnUiThread() {
        if (recognizer != null) { try { recognizer.cancel(); } catch (Exception ignored) { } recognizer.destroy(); recognizer = null; }
    }
}
