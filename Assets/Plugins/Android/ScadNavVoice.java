package com.scadnav.voice;

import android.app.Activity;
import android.content.Context;
import android.media.AudioAttributes;
import android.speech.tts.TextToSpeech;
import android.speech.tts.Voice;
import java.util.Locale;
import java.util.Set;

/** Android system speech bridge. Uses installed voices; it does not imitate any actor. */
public final class ScadNavVoice {
    private static TextToSpeech engine;
    private static boolean ready;
    private static String queuedText;
    private static String queuedLocale = "en-US";
    private static String queuedGender = "female";

    private ScadNavVoice() { }

    public static synchronized void initialize(Activity activity) {
        if (engine != null || activity == null) return;
        Context context = activity.getApplicationContext();
        engine = new TextToSpeech(context, status -> {
            synchronized (ScadNavVoice.class) {
                ready = status == TextToSpeech.SUCCESS;
                if (ready && queuedText != null) {
                    String text = queuedText;
                    String locale = queuedLocale;
                    String gender = queuedGender;
                    queuedText = null;
                    speak(text, locale, gender);
                }
            }
        });
        if (engine != null) {
            engine.setAudioAttributes(new AudioAttributes.Builder()
                .setUsage(AudioAttributes.USAGE_ASSISTANCE_NAVIGATION_GUIDANCE)
                .setContentType(AudioAttributes.CONTENT_TYPE_SPEECH)
                .build());
        }
    }

    public static synchronized void speak(String text, String languageTag, String gender) {
        if (text == null || text.trim().isEmpty()) return;
        if (engine == null || !ready) {
            queuedText = text;
            queuedLocale = languageTag;
            queuedGender = gender;
            return;
        }
        Locale desired = Locale.forLanguageTag(languageTag == null ? "en-US" : languageTag);
        int result = engine.setLanguage(desired);
        if (result == TextToSpeech.LANG_MISSING_DATA || result == TextToSpeech.LANG_NOT_SUPPORTED)
            engine.setLanguage(Locale.US);

        Voice best = null;
        Voice fallback = null;
        Set<Voice> voices = engine.getVoices();
        if (voices != null) {
            String wanted = gender == null ? "female" : gender.toLowerCase(Locale.ROOT);
            for (Voice voice : voices) {
                if (voice == null || voice.getLocale() == null) continue;
                Locale actual = voice.getLocale();
                if (!actual.getLanguage().equalsIgnoreCase(desired.getLanguage())) continue;
                String name = voice.getName().toLowerCase(Locale.ROOT);
                if (fallback == null) fallback = voice;
                if (name.contains(wanted)) { best = voice; break; }
            }
        }
        if (best != null) engine.setVoice(best);
        else {
            if (fallback != null) engine.setVoice(fallback);
            engine.setPitch("male".equalsIgnoreCase(gender) ? 0.92f : 1.08f);
        }
        engine.setSpeechRate(1.0f);
        engine.speak(text, TextToSpeech.QUEUE_FLUSH, null, "SCAD_NAV_GUIDE");
    }

    public static synchronized void stop() {
        queuedText = null;
        if (engine != null) engine.stop();
    }
}
