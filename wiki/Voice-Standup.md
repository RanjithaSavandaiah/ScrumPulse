# Voice standup

A Scrum Master can record a standup and have each person's update written for them.

1. Confirm that the squad has been told. Recording can't start until this is ticked.
2. Share the **entire screen** with system audio. Browsers can't capture sound from a single window.
3. Say each person's name before their turn.
4. Select **Log standups**. Updates matched to someone on the roster are saved straight away.

Nobody reviews the text before it's saved, so check the feed afterwards. Saved entries are marked as created by the scribe. Speakers who can't be matched are listed and not saved.

The button appears only when an AI provider is configured. You can also paste a transcript instead of recording.

## What it sends

The recording goes to Groq in 15-second chunks. The transcript, including names, goes to Groq or Gemini to be split by person. ScrumPulse doesn't store the recording or the transcript. See [Security](Security-Architecture) to turn this off.

## Why it records system audio

The browser's speech recognition hears only the local microphone, so it would miss everyone else on the call. Capturing system audio picks them up, and the microphone is mixed in to include the person sharing.

## Dictation

Text fields also support dictation. This uses the browser's own speech recognition where available, which in Chrome sends audio to Google. Other browsers fall back to recording, which needs Scrum Master access and a Groq key.
