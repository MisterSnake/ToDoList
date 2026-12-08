import { Injectable, computed, signal } from '@angular/core';

const SLOW_AFTER_MS = 5000;
const TICK_MS = 1000;

/** The backend calls that are waiting for an answer, to notice when the server is slow to wake up. */
@Injectable({ providedIn: 'root' })
export class PendingCallsStore {
  // The signals are only written, never read, by begin and end: a call may start inside an effect, which
  // must not come to depend on them.
  private readonly started = new Map<symbol, number>();
  private readonly startTimes = signal<readonly number[]>([]);
  private readonly now = signal(Date.now());
  private timer: ReturnType<typeof setInterval> | undefined;

  readonly slowCall = computed(() => this.startTimes().some((start) => this.now() - start >= SLOW_AFTER_MS));

  /** Records a call that starts now and returns the function that records its end. */
  begin(): () => void {
    const call = Symbol();
    this.started.set(call, Date.now());
    this.publish();
    this.timer ??= setInterval(() => this.now.set(Date.now()), TICK_MS);

    return () => this.end(call);
  }

  private end(call: symbol): void {
    this.started.delete(call);
    this.publish();

    if (this.started.size === 0) {
      clearInterval(this.timer);
      this.timer = undefined;
    }
  }

  private publish(): void {
    this.startTimes.set([...this.started.values()]);
    this.now.set(Date.now());
  }
}
