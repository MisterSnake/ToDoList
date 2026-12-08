import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { AppComponent } from './app/app.component';
import { APP_CONFIG } from './app/core/config/app-config';
import { startApplication } from './app/core/config/start-application';

startApplication(
  (config) =>
    bootstrapApplication(AppComponent, {
      providers: [...appConfig.providers, { provide: APP_CONFIG, useValue: config }],
    }),
  {
    fetch: (input, init) => window.fetch(input, init),
    page: document,
    reload: () => window.location.reload(),
  },
).catch((err) => console.error(err));
