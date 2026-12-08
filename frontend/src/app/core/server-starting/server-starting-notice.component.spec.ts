import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AppComponent } from '../../app.component';
import { PendingCallsStore } from './pending-calls-store';
import { ServerStartingNoticeComponent } from './server-starting-notice.component';

const TEXT = 'The server is starting. This can take up to a minute.';

describe('ServerStartingNoticeComponent', () => {
  let fixture: ComponentFixture<ServerStartingNoticeComponent>;
  let element: HTMLElement;
  let store: PendingCallsStore;

  beforeEach(async () => {
    vi.useFakeTimers();
    fixture = TestBed.createComponent(ServerStartingNoticeComponent);
    element = fixture.nativeElement as HTMLElement;
    store = TestBed.inject(PendingCallsStore);
    await render();
  });

  afterEach(() => vi.useRealTimers());

  async function render(elapsed = 0) {
    await vi.advanceTimersByTimeAsync(elapsed);
    fixture.detectChanges();
  }

  const status = () => element.querySelector('[role="status"]');

  it('has an empty status region before any call is slow, so that screen readers announce changes', () => {
    expect(status()).not.toBeNull();
    expect(status()?.textContent?.trim()).toBe('');
  });

  it('shows the notice with a progress bar while a call is slow, and hides it afterwards', async () => {
    const end = store.begin();
    await render(5000);

    expect(status()?.textContent?.trim()).toBe(TEXT);
    expect(status()?.querySelector('mat-progress-bar')).not.toBeNull();

    end();
    await render();

    expect(status()?.textContent?.trim()).toBe('');
    expect(element.querySelector('mat-progress-bar')).toBeNull();
  });
});

describe('application shell and slow calls', () => {
  it('has the starting notice above the error display and the view', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(AppComponent);
    await fixture.whenStable();

    const first = (fixture.nativeElement as HTMLElement).querySelector('main')?.firstElementChild;

    expect(first?.tagName.toLowerCase()).toBe('app-server-starting-notice');
  });
});
