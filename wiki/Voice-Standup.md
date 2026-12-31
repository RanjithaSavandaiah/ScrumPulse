# Voice standup

A Scrum Master can record a standup. AI suggests an update for each person, and the Scrum Master checks them before they are saved.

1. Confirm that the squad has been told. Recording can't start until this is ticked.
2. Share the **entire screen** with system audio. Browsers can't capture sound from a single window.
3. Say each person's name before their turn.
4. Select **Suggest updates**. It reads up to 14,000 characters at once, about a quarter of an hour of speech. Do a longer standup in two parts.
5. Check who said what, correct the text, and choose **Do not save this one** for what doesn't belong there. **Check who said this** marks updates the model wasn't sure about.
6. Select **Save**.

Speakers who aren't on the roster are listed, and their updates have to be added by hand. Saving again on the same day replaces what was saved from the first recording. Updates that people typed themselves stay as they are.

A saved update has no energy score, because only the person can give one. It is marked as created by the scribe, with the name of the person who checked it.

The button appears only when an AI provider is configured. You can also paste a transcript instead of recording.

## What it sends

The recording goes to Groq in 15-second chunks. The transcript, including names, goes to Groq as well, to be split by person. ScrumPulse doesn't store the recording or the transcript. See [Responsible AI](Responsible-AI) for the rules, and how to turn this off.

## Why it records system audio

The browser's speech recognition hears only the local microphone, so it would miss everyone else on the call. Capturing system audio picks them up, and the microphone is mixed in to include the person sharing.

## Dictation

Text fields also support dictation. This uses the browser's own speech recognition where available, which in Chrome sends audio to Google. Other browsers fall back to recording, which needs Scrum Master access and a Groq key.
