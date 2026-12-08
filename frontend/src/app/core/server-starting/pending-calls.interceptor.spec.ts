import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { appConfig } from '../../app.config';
import { APP_CONFIG } from '../config/app-config';
import { PendingCallsStore } from './pending-calls-store';
import { pendingCallsInterceptor } from './pending-calls.interceptor';

describe('pendingCallsInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  let store: PendingCallsStore;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([pendingCallsInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    store = TestBed.inject(PendingCallsStore);
  });

  afterEach(() => vi.useRealTimers());

  function slowGet(url = '/api/tasks') {
    const next = vi.fn();
    const error = vi.fn();
    const subscription = http.get(url).subscribe({ next, error });
    const call = backend.expectOne(url);
    vi.advanceTimersByTime(5000);

    return { call, subscription, next, error };
  }

  it('reports a call that is still waiting after 5 seconds, until it succeeds', () => {
    const { call } = slowGet();
    expect(store.slowCall()).toBe(true);

    call.flush({});

    expect(store.slowCall()).toBe(false);
  });

  it('stops reporting when the call fails, and passes the error on', () => {
    const { call, error } = slowGet();

    call.flush(null, { status: 500, statusText: 'Error' });

    expect(store.slowCall()).toBe(false);
    expect(error).toHaveBeenCalledOnce();
  });

  it('stops reporting when the call is cancelled', () => {
    const { subscription } = slowGet();

    subscription.unsubscribe();

    expect(store.slowCall()).toBe(false);
  });

  it('never reports a call that answers within 5 seconds', () => {
    http.get('/api/tasks').subscribe();
    vi.advanceTimersByTime(4000);

    backend.expectOne('/api/tasks').flush({});
    vi.advanceTimersByTime(60_000);

    expect(store.slowCall()).toBe(false);
  });

  it('does not cancel a call that takes 60 seconds', () => {
    const { call, next } = slowGet();
    vi.advanceTimersByTime(55_000);

    expect(call.cancelled).toBe(false);
    call.flush({ ok: true });

    expect(next).toHaveBeenCalledExactlyOnceWith({ ok: true });
  });

  it('ignores calls to another origin', () => {
    slowGet('https://elsewhere.example/api');

    expect(store.slowCall()).toBe(false);
  });
});

describe('application HTTP configuration for slow calls', () => {
  afterEach(() => vi.useRealTimers());

  it('watches calls that are sent to the configured API', () => {
    vi.useFakeTimers();
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        ...appConfig.providers,
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiBaseUrl: 'https://api.example.net' } },
      ],
    });
    TestBed.inject(HttpClient).get('/health').subscribe();

    vi.advanceTimersByTime(5000);

    expect(TestBed.inject(PendingCallsStore).slowCall()).toBe(true);
    TestBed.inject(HttpTestingController).expectOne('https://api.example.net/health').flush({});
  });
});
