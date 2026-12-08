import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ErrorBannerComponent } from './core/errors/error-banner.component';
import { ToolbarComponent } from './core/layout/toolbar.component';
import { ServerStartingNoticeComponent } from './core/server-starting/server-starting-notice.component';

@Component({
  imports: [ErrorBannerComponent, RouterOutlet, ServerStartingNoticeComponent, ToolbarComponent],
  selector: 'app-root',
  styleUrl: './app.component.scss',
  templateUrl: './app.component.html',
})
export class AppComponent {}
