import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { errorInterceptor } from './error.interceptor';

describe('errorInterceptor', () => {
  let httpClient: HttpClient;
  let httpTestingController: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting()
      ]
    });

    httpClient = TestBed.inject(HttpClient);
    httpTestingController = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpTestingController.verify();
  });

  it('should intercept 500 error and transform into informative Error message', (done) => {
    spyOn(console, 'error');
    httpClient.get('/api/test-endpoint').subscribe({
      next: () => fail('should have failed with 500'),
      error: (error: Error) => {
        expect(error).toBeTruthy();
        expect(error.message).toContain('Database connection timeout');
        expect(console.error).toHaveBeenCalled();
        done();
      }
    });

    const request = httpTestingController.expectOne('/api/test-endpoint');
    request.flush(
      { title: 'Server Error', detail: 'Database connection timeout' },
      { status: 500, statusText: 'Internal Server Error' }
    );
  });

  it('should say what to do when the session has ended', () => {
    spyOn(console, 'error');
    let message = '';
    const send = (url: string) => {
      httpClient.get(url).subscribe({ error: (error: Error) => (message = error.message) });
      httpTestingController.expectOne(url).flush(null, { status: 401, statusText: '' });
      return message;
    };

    expect(send('/api/workitems')).toContain('join your squad again');
    expect(send('/api/auth/verify-pin')).withContext('a wrong PIN is something else').not.toContain('join your squad again');
  });

  it('should handle network connection failure status 0', (done) => {
    spyOn(console, 'error');
    httpClient.get('/api/network-offline').subscribe({
      next: () => fail('should have failed with network error'),
      error: (error: Error) => {
        expect(error).toBeTruthy();
        expect(error.message).toContain('The server cannot be reached');
        expect(console.error).toHaveBeenCalled();
        done();
      }
    });

    const request = httpTestingController.expectOne('/api/network-offline');
    request.error(new ProgressEvent('error'), { status: 0, statusText: 'Unknown Error' });
  });
});
