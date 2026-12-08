import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { appConfig } from '../../app.config';
import { AuthStore } from '../auth/auth-store';
import { apiBaseUrlInterceptor } from './api-base-url.interceptor';
import { APP_CONFIG } from './app-config';

const BASE = 'https://api.example.net';

describe('apiBaseUrlInterceptor', () => {
  function requestedUrl(apiBaseUrl: string, url: string, expected: string) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([apiBaseUrlInterceptor])),
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiBaseUrl } },
      ],
    });
    TestBed.inject(HttpClient).get(url).subscribe();

    return TestBed.inject(HttpTestingController).expectOne(expected).request.url;
  }

  it.each(['/api/tasks', '/api/auth/login', '/health', '/health?full=true'])('prefixes %s', (url) => {
    expect(requestedUrl(BASE, url, BASE + url)).toBe(BASE + url);
  });

  it('puts exactly one slash after a base URL that ends with one', () => {
    expect(requestedUrl(`${BASE}/`, '/api/tasks', `${BASE}/api/tasks`)).toBe(`${BASE}/api/tasks`);
  });

  it.each(['/config.json', '/healthz', '/apis', 'https://elsewhere.example/api/tasks', '//elsewhere.example/api/x'])(
    'leaves %s unchanged',
    (url) => {
      expect(requestedUrl(BASE, url, url)).toBe(url);
    },
  );

  it.each(['/api/tasks', '/health'])('changes nothing with an empty base URL: %s', (url) => {
    expect(requestedUrl('', url, url)).toBe(url);
  });
});

describe('application HTTP configuration with an API base URL', () => {
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        ...appConfig.providers,
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiBaseUrl: BASE } },
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    TestBed.inject(AuthStore).start({
      accessToken: 'the-token',
      expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
      user: { id: 'user-1', displayName: 'Ana' },
    });
  });

  afterEach(() => backend.verify());

  it('sends the token with a call to the API, keeping its query parameters', () => {
    http.get('/api/tasks', { params: { page: 2 } }).subscribe();

    const call = backend.expectOne(`${BASE}/api/tasks?page=2`);

    expect(call.request.headers.get('Authorization')).toBe('Bearer the-token');
    call.flush({});
  });

  it.each(['/api/auth/login', '/api/auth/register'])('sends no token to %s', (url) => {
    http.post(url, {}).subscribe();

    const call = backend.expectOne(BASE + url);

    expect(call.request.headers.has('Authorization')).toBe(false);
    call.flush({});
  });
});
