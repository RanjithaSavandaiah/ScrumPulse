import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { DEMO } from '../testing/demo-session.spec';
import { DemoModeService } from './demo-mode.service';
import { demoInterceptor } from './demo.interceptor';

describe('Demo mode', () => {
  let client: HttpClient;
  let http: HttpTestingController;
  let demoMode: DemoModeService;
  let navigate: jasmine.Spy;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([demoInterceptor])), provideHttpClientTesting()] });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    demoMode = TestBed.inject(DemoModeService);
    navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
  });

  afterEach(() => sessionStorage.clear());

  const headerOf = (url: string) => {
    client.get(url).subscribe();
    return http.expectOne(url).request.headers.get('X-Demo');
  };

  it('sends every request to the sample squads, and only while it is on', () => {
    expect(headerOf('/api/sprints')).toBeNull();
    demoMode.open(DEMO);
    expect([headerOf('/api/sprints'), headerOf('/assets/config.json')]).toEqual(['demo-1', null]);
  });

  it('starts with a new copy each time, and deletes the one before', () => {
    demoMode.open(DEMO);
    demoMode.start().subscribe();
    expect(http.expectOne({ method: 'DELETE', url: '/api/demo' }).request.headers.get('X-Demo')).toBe('demo-1');
    const start = http.expectOne({ method: 'POST', url: '/api/demo' });
    expect(start.request.headers.has('X-Demo')).toBeFalse();
    start.flush({ ...DEMO, id: 'demo-2' });
    expect(demoMode.session()?.id).toBe('demo-2');
  });

  it('starts again once when the server has deleted it, however many requests fail', () => {
    demoMode.open(DEMO);
    for (const url of ['/api/sprints', '/api/kudos']) client.get(url).subscribe({ error: () => undefined });
    for (const url of ['/api/sprints', '/api/kudos']) http.expectOne(url).flush(null, { status: 410, statusText: 'Gone' });

    expect(demoMode.isActive()).toBeFalse();
    expect(navigate).toHaveBeenCalledOnceWith(['/demo'], { queryParams: { ended: true } });
  });

  it('goes on after an ordinary error', () => {
    demoMode.open(DEMO);
    client.get('/api/sprints').subscribe({ error: () => undefined });
    http.expectOne('/api/sprints').flush(null, { status: 500, statusText: 'Error' });
    expect(demoMode.isActive()).toBeTrue();
  });
});
