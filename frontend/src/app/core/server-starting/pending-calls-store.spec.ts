import { TestBed } from '@angular/core/testing';
import { PendingCallsStore } from './pending-calls-store';

describe('PendingCallsStore', () => {
  let store: PendingCallsStore;

  beforeEach(() => {
    vi.useFakeTimers();
    store = TestBed.inject(PendingCallsStore);
  });

  afterEach(() => vi.useRealTimers());

  it('reports a slow call once it has been waiting for 5 seconds', () => {
    store.begin();

    vi.advanceTimersByTime(4000);
    expect(store.slowCall()).toBe(false);
    vi.advanceTimersByTime(1000);
    expect(store.slowCall()).toBe(true);
  });

  it('stops reporting when the slow call ends', () => {
    const end = store.begin();
    vi.advanceTimersByTime(6000);

    end();

    expect(store.slowCall()).toBe(false);
  });

  it('keeps reporting while another slow call is waiting', () => {
    const first = store.begin();
    store.begin();
    vi.advanceTimersByTime(6000);

    first();

    expect(store.slowCall()).toBe(true);
  });

  it('does not count a call that started after the slow one ended', () => {
    const slow = store.begin();
    vi.advanceTimersByTime(6000);
    store.begin();

    slow();

    expect(store.slowCall()).toBe(false);
  });

  it('runs its timer only while calls are in flight', () => {
    const first = store.begin();
    const second = store.begin();
    expect(vi.getTimerCount()).toBe(1);

    first();
    expect(vi.getTimerCount()).toBe(1);
    second();

    expect(vi.getTimerCount()).toBe(0);
  });
});
