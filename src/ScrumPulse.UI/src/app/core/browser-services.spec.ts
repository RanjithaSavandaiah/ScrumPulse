import { Component, PLATFORM_ID, signal } from '@angular/core';
import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { FormField, form, maxLength, required, validate } from '@angular/forms/signals';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { PageMetadataService } from '../marketing/page-metadata.service';
import { ConfirmationPopupComponent } from './components/confirmation-popup/confirmation-popup.component';
import { FieldErrorComponent } from './components/field-error/field-error.component';
import { PersistSelectionDirective } from './directives/persist-selection.directive';
import { DemoModeService } from '../demo/demo-mode.service';
import { apiInterceptors } from './interceptors/api-interceptors';
import { errorInterceptor } from './interceptors/error.interceptor';
import { BoardConnectionService } from './services/board-connection.service';
import { NotificationService } from './services/notification.service';
import { ThemeService } from './services/theme.service';
import * as state from './state';
import { DEMO } from '../testing/demo-session.spec';
import { readRole, rememberRole } from './utils/remembered-choices';

const settle = () => new Promise(resolve => setTimeout(resolve));

describe('Store selectors', () => {
  it('report loading and errors for every feature', () => {
    const slices = { sprints: 'Sprints', workItems: 'WorkItems' };
    const root = Object.fromEntries(Object.keys(state.appReducers).map(name => [name, { ...(state.appReducers as never as Record<string, (slice: undefined, action: object) => object>)[name](undefined, { type: 'init' }), loading: true, error: 'down' }]));

    const loading = Object.entries(state).filter(([name, value]) => /^select.*(Loading|Error)$/.test(name) && typeof value === 'function') as [string, (root: object) => unknown][];
    expect(loading.length).toBeGreaterThan(Object.keys(slices).length);
    for (const [name, selector] of loading) expect(selector(root)).withContext(name).toBe(name.endsWith('Error') ? 'down' : true);
  });
});

describe('Messages', () => {
  it('chooses an icon and duration, and disappears again', fakeAsync(() => {
    const service = TestBed.inject(NotificationService);
    (['success', 'danger', 'warning', 'info'] as const).forEach(variant => service.show({ title: 'x', variant }));
    service.show({ title: 'Default' });
    service.show({ title: 'Stays', durationMs: 0 });
    expect(service.notifications().map(item => item.icon)).toEqual(['check-circle', 'trash-2', 'alert-triangle', 'sparkles', 'check-circle', 'check-circle']);
    tick(5000);
    expect(service.notifications().map(item => item.title)).toEqual(['Stays']);

    const popup = TestBed.createComponent(ConfirmationPopupComponent).componentInstance;
    expect(new Set(['success', 'danger', 'warning', 'info', '?'].map(variant => popup.getVariantColor(variant))).size).toBe(5);
    popup.onDismiss(popup.notifications[0].id);
    expect(popup.notifications).toEqual([]);
  }));

  it('explains an invalid field once somebody has used it, and follows the correction', () => {
    @Component({
      imports: [FormField, FieldErrorComponent],
      template: `<input [formField]="field" /><app-field-error [field]="field" [showImmediately]="submitted()" />`
    })
    class FormComponent {
      readonly submitted = signal(false);
      readonly field = form(signal(''), path => {
        required(path, { message: 'Title is required.' });
        maxLength(path, 3, { message: 'Title is too long.' });
        validate(path, ({ value }) => (value() === '?' ? { kind: 'unnamed' } : undefined));
      });
    }
    const fixture = TestBed.createComponent(FormComponent);
    const message = () => {
      fixture.detectChanges();
      return fixture.nativeElement.textContent.trim();
    };
    const type = (value: string) => {
      const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      return message();
    };

    expect(message()).toBe('');
    fixture.componentInstance.submitted.set(true);
    expect(message()).toBe('Title is required.');
    fixture.componentInstance.submitted.set(false);

    expect([type('abcd'), type('?'), type('ab'), type('')]).toEqual(['Title is too long.', 'This field is not valid.', '', 'Title is required.']);
  });

  it('turns a failed request into the clearest message available', () => {
    spyOn(console, 'error');
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([errorInterceptor])), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    const messageFor = (respond: (request: ReturnType<HttpTestingController['expectOne']>) => void) => {
      let message = '';
      TestBed.inject(HttpClient).get('/x').subscribe({ error: (failure: Error) => (message = failure.message) });
      respond(http.expectOne('/x'));
      return message;
    };
    const status = { status: 400, statusText: 'Bad Request' };

    expect(messageFor(request => request.flush({ message: 'A', detail: 'B' }, status))).toBe('A');
    expect(messageFor(request => request.flush({ detail: 'B', title: 'C' }, status))).toBe('B');
    expect(messageFor(request => request.flush({ title: 'C' }, status))).toBe('C');
    expect(messageFor(request => request.flush({ error: 'D' }, status))).toBe('D');
    expect(messageFor(request => request.flush({ title: 'C', errors: { Name: ['Too short'], Goal: ['Missing'] } }, status))).toBe('Too short, Missing');
    expect(messageFor(request => request.flush(null, status))).toBe('HTTP 400: Bad Request');
    expect(messageFor(request => request.error(new ProgressEvent('offline')))).toContain('The server cannot be reached');
    expect(messageFor(request => request.error(new ErrorEvent('broken', { message: 'broken' })))).toBe('Client Error: broken');
  });
});

describe('Browser settings', () => {
  const useServer = () => TestBed.overrideProvider(PLATFORM_ID, { useValue: 'server' });

  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());

  it('remembers the theme', () => {
    localStorage.setItem('scrumpulse.theme', 'light');
    const theme = TestBed.inject(ThemeService);
    expect(theme.theme()).toBe('light');
    theme.toggle();
    expect([localStorage.getItem('scrumpulse.theme'), document.documentElement.getAttribute('data-theme')]).toEqual(['dark', 'dark']);
  });

  for (const [prefersLight, expected] of [[true, 'light'], [false, 'dark']] as const) {
    it(`starts ${expected} when that is the system setting`, () => {
      spyOn(window, 'matchMedia').and.returnValue({ matches: prefersLight } as MediaQueryList);

      expect(TestBed.inject(ThemeService).theme()).toBe(expected);
    });
  }

  it('keeps working without storage or a browser', () => {
    spyOn(Storage.prototype, 'getItem').and.throwError('blocked');
    spyOn(Storage.prototype, 'setItem').and.throwError('blocked');
    const theme = TestBed.inject(ThemeService);
    theme.setTheme('light');
    expect(theme.isDark()).toBeFalse();

    TestBed.resetTestingModule();
    useServer();
    const onServer = TestBed.inject(ThemeService);
    onServer.setTheme('light');
    expect(onServer.theme()).toBe('light');
  });

  @Component({
    imports: [FormField, PersistSelectionDirective],
    template: `<select [persistSelection]="key" [formField]="field">@for (option of options(); track option) {<option [value]="option">{{ option }}</option>}</select>`
  })
  class PickerComponent {
    key = 'picker';
    readonly value = signal('');
    readonly field = form(this.value);
    readonly options = signal(['a', 'b', '__join__']);
  }

  function picker(options = ['a', 'b', '__join__']) {
    const fixture = TestBed.createComponent(PickerComponent);
    fixture.componentInstance.options.set(options);
    fixture.detectChanges();
    const element = fixture.nativeElement.querySelector('select') as HTMLSelectElement;
    const choose = (value: string) => {
      element.value = value;
      element.dispatchEvent(new Event('input'));
      element.dispatchEvent(new Event('change'));
    };
    return { fixture, element, choose };
  }

  it('restores a dropdown, also when its options arrive later', async () => {
    picker().choose('b');
    const early = picker();
    await settle();
    expect([early.element.value, early.fixture.componentInstance.value()]).toEqual(['b', 'b']);
    picker().choose('__join__');
    expect(localStorage.getItem('scrumpulse.selection.picker')).toBe('b');

    const late = picker([]);
    await settle();
    late.fixture.componentInstance.options.set(['a', 'b']);
    late.fixture.detectChanges();
    await settle();
    expect(late.element.value).toBe('b');
    late.fixture.destroy();

    const outsideAngular = picker([]);
    await settle();
    outsideAngular.element.add(new Option('b', 'b'));
    await settle();
    expect(outsideAngular.element.value).toBe('b');

    const chosen = picker(['a']);
    await settle();
    chosen.choose('a');
    localStorage.setItem('scrumpulse.selection.picker', 'b');
    chosen.element.add(new Option('b', 'b'));
    await settle();
    expect(chosen.element.value).toBe('a');
  });

  it('leaves dropdowns alone without storage or a browser', () => {
    spyOn(Storage.prototype, 'getItem').and.throwError('blocked');
    spyOn(Storage.prototype, 'setItem').and.throwError('blocked');
    const blocked = picker();
    expect(() => blocked.choose('b')).not.toThrow();

    TestBed.resetTestingModule();
    useServer();
    expect(() => picker().choose('a')).not.toThrow();
  });

  it('starts the demo for this visit only, also without storage', () => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClientTesting()] });
    TestBed.inject(DemoModeService).open(DEMO);
    localStorage.setItem('scrumpulse_current_role', 'QaEngineer');
    rememberRole('Developer');
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [provideHttpClientTesting()] });
    expect(TestBed.inject(DemoModeService).session()).toEqual(DEMO);
    expect(readRole()).toBe('Developer');
    TestBed.inject(DemoModeService).end();
    expect(readRole()).withContext('the choice for the real squad').toBe('QaEngineer');
    expect(Object.keys(sessionStorage)).toEqual([]);

    spyOn(Storage.prototype, 'getItem').and.throwError('blocked');
    spyOn(Storage.prototype, 'setItem').and.throwError('blocked');
    TestBed.resetTestingModule();
    TestBed.inject(DemoModeService).open(DEMO);
    expect(TestBed.inject(DemoModeService).isActive()).toBeTrue();

    TestBed.resetTestingModule();
    useServer();
    TestBed.inject(DemoModeService).open(DEMO);
    expect(TestBed.inject(DemoModeService).isActive()).toBeTrue();
  });

  it('sends the session cookie to this application only', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors(apiInterceptors)), provideHttpClientTesting()] });
    const client = TestBed.inject(HttpClient);
    const http = TestBed.inject(HttpTestingController);
    const sendsCookie = (url: string) => {
      client.get(url).subscribe();
      return http.expectOne(url).request.withCredentials;
    };
    expect([sendsCookie('/api/sprints'), sendsCookie('https://example.com/feed')]).toEqual([true, false]);
  });

  it('describes each page to search engines', () => {
    document.querySelector("link[rel='canonical']")?.remove();
    const metadata = TestBed.inject(PageMetadataService);
    const tag = (selector: string) => document.querySelector(selector)?.getAttribute('content');

    metadata.apply({ title: 'Post', description: 'About', path: '/blog/x', publishedOn: '2026-01-01' });
    expect([document.title, tag("meta[property='og:type']"), tag("meta[property='article:published_time']")]).toEqual(['Post', 'article', '2026-01-01']);
    metadata.apply({ title: 'Home', description: 'Home', path: '/' });
    expect([tag("meta[property='og:type']"), tag("meta[property='article:published_time']")]).toEqual(['website', undefined]);
    expect(document.querySelector("link[rel='canonical']")?.getAttribute('href')).toMatch(/\/$/);
  });

  it('sends board states by code and reads them by name', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const service = TestBed.inject(BoardConnectionService);
    const http = TestBed.inject(HttpTestingController);
    service.saveConnection({ organizationUrl: 'x', projectName: 'y' } as never).subscribe();
    expect(http.expectOne('/api/board-connections').request.body.stateMapping).toBeUndefined();
    service.saveConnection({ stateMapping: { New: 'Backlog', Odd: 'Unknown', Coded: 3 } } as never).subscribe();
    expect(http.expectOne('/api/board-connections').request.body.stateMapping).toEqual({ New: 0, Odd: 'Unknown', Coded: 3 });

    const read: object[] = [];
    for (const body of [{ azureDevOpsDefaults: { New: 0, Active: 'InProgress', Odd: 99 } }, {}]) {
      service.getStateMappingDefaults().subscribe(defaults => read.push(defaults.azureDevOpsDefaults));
      http.expectOne('/api/board-connections/state-mapping-defaults').flush(body);
    }
    expect(read).toEqual([{ New: 'Backlog', Active: 'InProgress', Odd: 99 }, {}]);
  });
});
