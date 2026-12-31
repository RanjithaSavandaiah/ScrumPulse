import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { SquadHarness } from '../../testing/squad-harness.spec';
import { VoiceCaptureBarComponent } from '../components/voice-capture-bar/voice-capture-bar.component';
import { LiveSpeechRecognitionService } from './live-speech-recognition.service';
import { MeetingAudioCaptureService } from './meeting-audio-capture.service';
import { VoiceDictationService } from './voice-dictation.service';

/** Enough of the browser's recorder to drive the service by hand. */
class FakeRecorder {
  static last: FakeRecorder;
  static supported = ['audio/webm'];
  static isTypeSupported = (type: string) => FakeRecorder.supported.includes(type);
  state = 'inactive';
  ondataavailable: ((event: { data: Blob }) => void) | null = null;
  onerror: (() => void) | null = null;
  constructor(readonly stream: unknown, readonly options: { mimeType: string }) { FakeRecorder.last = this; }
  start() { this.state = 'recording'; }
  stop() { this.state = 'inactive'; }
}

const settle = () => new Promise(resolve => setTimeout(resolve));

function fakeStream(audio = 1, video = 0) {
  const track = () => Object.assign(new EventTarget(), { stop: jasmine.createSpy('stop') });
  const tracks = { audio: Array.from({ length: audio }, track), video: Array.from({ length: video }, track) };
  return {
    tracks,
    getAudioTracks: () => tracks.audio,
    getVideoTracks: () => [...tracks.video],
    getTracks: () => [...tracks.audio, ...tracks.video],
    removeTrack: jasmine.createSpy('removeTrack')
  };
}

describe('Recording a call', () => {
  const STATUS = '/api/standup-scribe/status';
  const TRANSCRIBE = '/api/standup-scribe/transcribe';
  let service: MeetingAudioCaptureService;
  let http: HttpTestingController;
  let screen: jasmine.Spy;
  let microphone: jasmine.Spy;
  const originals = { MediaRecorder: window.MediaRecorder, AudioContext: window.AudioContext };
  const browser = window as unknown as Record<string, unknown>;

  beforeEach(() => {
    browser['MediaRecorder'] = FakeRecorder;
    FakeRecorder.supported = ['audio/webm'];
    browser['AudioContext'] = class {
      createMediaStreamDestination = () => ({ stream: 'mixed' });
      createMediaStreamSource = () => ({ connect: () => undefined });
      close = () => Promise.reject(new Error('closed'));
    };
    screen = spyOn(navigator.mediaDevices, 'getDisplayMedia').and.callFake(async () => fakeStream(1, 1) as never);
    microphone = spyOn(navigator.mediaDevices, 'getUserMedia').and.callFake(async () => fakeStream() as never);
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(MeetingAudioCaptureService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
    Object.assign(browser, originals);
  });

  async function start(options?: { includeSystemAudio?: boolean }, available: boolean | 'down' = true) {
    const started = service.start(options);
    const request = http.expectOne(STATUS);
    if (available === 'down') request.flush('no', { status: 500, statusText: 'x' });
    else request.flush({ transcriptionAvailable: available });
    await started;
  }

  it('does not record when nothing could transcribe it', async () => {
    for (const available of [false, 'down'] as const) {
      await start({}, available);
      expect([service.status(), screen.calls.count()]).toEqual(['error', 0]);
      expect(service.errorMessage()).toContain('no transcription provider');
    }
  });

  it('records the call and microphone together, without the picture', async () => {
    const shared = fakeStream(1, 1);
    screen.and.resolveTo(shared as never);
    await start();
    expect([service.isCapturing(), service.isMicrophoneIncluded(), FakeRecorder.last.stream, FakeRecorder.last.options.mimeType]).toEqual([true, true, 'mixed', 'audio/webm']);
    expect(shared.tracks.video[0].stop).toHaveBeenCalled();
    await service.start();
    expect(screen).toHaveBeenCalledTimes(1);

    shared.tracks.audio[0].dispatchEvent(new Event('ended'));
    expect(service.status()).toBe('stopped');
    expect(shared.tracks.audio[0].stop).toHaveBeenCalled();
  });

  it('records the call alone when the microphone is refused or cannot be mixed', async () => {
    microphone.and.rejectWith(new Error('refused'));
    await start();
    expect([service.isCapturing(), service.isMicrophoneIncluded()]).toEqual([true, false]);
    service.reset();

    const own = fakeStream();
    microphone.and.resolveTo(own as never);
    browser['AudioContext'] = class { constructor() { throw new Error('none'); } };
    await start();
    expect([service.isCapturing(), service.isMicrophoneIncluded()]).toEqual([true, false]);
    expect(own.tracks.audio[0].stop).toHaveBeenCalled();
  });

  it('explains when no sound was shared, and stays quiet when sharing is cancelled', async () => {
    screen.and.resolveTo(fakeStream(0, 1) as never);
    await start();
    expect(service.errorMessage()).toContain('No audio was shared');
    screen.and.rejectWith(new Error('cancelled'));
    service.reset();
    await start();
    expect([service.status(), service.errorMessage()]).toEqual(['idle', null]);
  });

  it('says so in a browser that cannot share audio', async () => {
    Object.assign(service, { isSupported: false });
    await start();
    expect(service.errorMessage()).toContain('cannot capture meeting audio');
  });

  it('records the microphone alone for dictation', async () => {
    FakeRecorder.supported = [];
    await start({ includeSystemAudio: false });
    expect([service.isCapturing(), service.isMicrophoneIncluded(), screen.calls.count(), FakeRecorder.last.options.mimeType]).toEqual([true, true, 0, '']);
    FakeRecorder.last.ondataavailable!({ data: new Blob(['x']) });
    http.expectOne(TRANSCRIBE).flush({ text: 'hello' });
    await settle();
    expect(service.transcript()).toBe('hello');
    FakeRecorder.last.onerror!();
    expect(service.errorMessage()).toContain('stopped unexpectedly');
    service.stop();
    expect(service.status()).toBe('error');

    microphone.and.rejectWith(new Error('refused'));
    await start({ includeSystemAudio: false });
    expect(service.errorMessage()).toContain('Microphone access was refused');
  });

  it('puts transcribed pieces in the order they were spoken', async () => {
    await start();
    const send = (size = 1) => FakeRecorder.last.ondataavailable!({ data: new Blob(['x'.repeat(size)]) });
    send(0);
    send();
    send();
    send();
    const [first, second, third] = http.match(TRANSCRIBE);
    expect(service.isTranscribing()).toBeTrue();
    second.flush({ text: 'world' });
    first.flush({ text: 'hello' });
    third.flush('no', { status: 500, statusText: 'x' });
    await settle();
    expect([service.transcript(), service.isTranscribing()]).toEqual(['hello world', false]);
    expect(service.errorMessage()).toContain('could not be transcribed');

    FakeRecorder.last.onerror!();
    expect(service.status()).toBe('error');
    service.overwriteTranscript('typed');
    expect(service.transcript()).toBe('typed');
    service.overwriteTranscript('');
    service.reset();
    expect([service.transcript(), service.status()]).toEqual(['', 'idle']);
  });

  it('feeds recorded speech to the chosen field when live recognition is missing', async () => {
    jasmine.clock().install();
    try {
      const dictation = TestBed.inject(VoiceDictationService);
      spyOn(TestBed.inject(LiveSpeechRecognitionService), 'start').and.returnValue(false);
      const record = spyOn(service, 'start').and.resolveTo();
      const typed: string[] = [];
      const field = { label: 'Notes', append: (text: string) => typed.push(text) };
      dictation.setTarget(field);

      await dictation.startDictation();
      expect(record).toHaveBeenCalledWith({ includeSystemAudio: false });
      const capturing = spyOn(service, 'isCapturing').and.returnValue(true);
      service.overwriteTranscript('hello');
      jasmine.clock().tick(500);
      service.overwriteTranscript('hello   ');
      capturing.and.returnValue(false);
      jasmine.clock().tick(500);
      dictation.stop();
      expect(typed.join('').trim()).toBe('hello');

      await dictation.startMeetingCapture();
      expect([dictation.source(), record.calls.mostRecent().args[0]]).toEqual(['meeting', { includeSystemAudio: true }]);
      dictation.clearTarget({ label: 'Other', append: () => undefined });
      expect(dictation.hasTarget()).toBeTrue();
      dictation.clearTarget(field);
      service.overwriteTranscript('nobody listens');
      dictation.reset();
      expect(typed.join('').trim()).toBe('hello');
    } finally {
      jasmine.clock().uninstall();
    }
  });

  it('asks for the microphone before dictating', async () => {
    const live = TestBed.inject(LiveSpeechRecognitionService);
    const listen = spyOn(live, 'start').and.callFake(onText => { onText('hi'); return true; });
    const permission = spyOn(navigator.permissions, 'query').and.resolveTo({ state: 'granted' } as PermissionStatus);
    const dictation = TestBed.inject(VoiceDictationService);
    await dictation.startDictation();
    expect(microphone).not.toHaveBeenCalled();

    permission.and.rejectWith(new Error('unsupported'));
    await dictation.startDictation();
    expect(microphone).toHaveBeenCalledTimes(1);
    microphone.and.rejectWith({ name: 'NotFoundError' });
    await dictation.startDictation();
    expect(listen).toHaveBeenCalledTimes(3);
    for (const name of ['NotAllowedError', 'PermissionDeniedError']) {
      microphone.and.rejectWith({ name });
      await dictation.startDictation();
    }
    expect(listen).toHaveBeenCalledTimes(3);
    expect(dictation.errorMessage()).toContain('Microphone access was refused');
  });
});

describe('Voice bar', () => {
  it('shows in the workspace only, and asks for consent before a call', async () => {
    new SquadHarness();
    const fixture = TestBed.createComponent(VoiceCaptureBarComponent);
    const bar = fixture.componentInstance as unknown as Record<string, any>;
    const dictation = bar['dictation'] as VoiceDictationService;
    const [dictate, call, stop] = [spyOn(dictation, 'startDictation').and.resolveTo(), spyOn(dictation, 'startMeetingCapture').and.resolveTo(), spyOn(dictation, 'stop')];
    expect(fixture.componentInstance.isVisible()).toBeFalse();
    await TestBed.inject(Router).navigateByUrl('/').catch(() => undefined);
    spyOn(dictation, 'isCapturing').and.returnValue(true);

    await bar['dictate']();
    bar['requestMeetingCapture']();
    bar['cancelConsent']();
    expect([bar['isAwaitingConsent'](), call.calls.count()]).toEqual([false, 0]);
    bar['requestMeetingCapture']();
    await bar['confirmMeetingCapture']();
    bar['stop']();
    expect([dictate.calls.count(), call.calls.count(), stop.calls.count(), bar['isAwaitingConsent']()]).toEqual([1, 1, 1, false]);
  });
});
