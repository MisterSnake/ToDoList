import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { PendingCallsStore } from './pending-calls-store';

/** Tells that a slow answer is expected while the idle server wakes up. It blocks nothing. */
@Component({
  selector: 'app-server-starting-notice',
  imports: [MatProgressBarModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './server-starting-notice.component.scss',
  template: `
    <div role="status">
      @if (pendingCalls.slowCall()) {
        <div class="notice">
          <mat-progress-bar mode="indeterminate" aria-label="Waiting for the server" />
          <p class="notice__text">The server is starting. This can take up to a minute.</p>
        </div>
      }
    </div>
  `,
})
export class ServerStartingNoticeComponent {
  protected readonly pendingCalls = inject(PendingCallsStore);
}
