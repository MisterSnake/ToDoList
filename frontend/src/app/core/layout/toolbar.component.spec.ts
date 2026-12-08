import { BreakpointObserver } from '@angular/cdk/layout';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { AuthStore } from '../auth/auth-store';
import { ToolbarComponent } from './toolbar.component';

describe('ToolbarComponent', () => {
  let fixture: ComponentFixture<ToolbarComponent>;
  let element: HTMLElement;
  let breakpoint: BehaviorSubject<{ matches: boolean }>;
  let observe: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    sessionStorage.clear();
    breakpoint = new BehaviorSubject<{ matches: boolean }>({ matches: false });
    observe = vi.fn(() => breakpoint);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'login', children: [] },
          { path: 'tasks', children: [] },
        ]),
        { provide: BreakpointObserver, useValue: { observe } },
      ],
    });
  });

  async function render({ signedIn = false, compact = false } = {}): Promise<void> {
    breakpoint.next({ matches: compact });
    if (signedIn) {
      TestBed.inject(AuthStore).start({
        accessToken: 'token',
        expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
        user: { id: 'user-1', displayName: 'Ana Pérez' },
      });
    }
    fixture = TestBed.createComponent(ToolbarComponent);
    element = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  }

  const actionsIn = (root: ParentNode) =>
    Array.from(root.querySelectorAll<HTMLElement>('a[data-action], button[data-action]'));
  const labelsIn = (root: ParentNode) => actionsIn(root).map((action) => action.textContent?.trim());
  const action = (root: ParentNode, name: string) =>
    root.querySelector<HTMLElement>(`[data-action="${name}"]`)!;
  const menuTrigger = () => element.querySelector<HTMLButtonElement>('button[aria-label="Account menu"]');
  // Menus are rendered in an overlay outside the component.
  const menu = () => document.querySelector<HTMLElement>('.mat-mdc-menu-panel');

  async function openMenu(): Promise<HTMLElement> {
    menuTrigger()!.click();
    await fixture.whenStable();
    return menu()!;
  }

  describe('on a wide screen', () => {
    it('shows the app name, "Log in" and "Sign up" to anonymous users', async () => {
      await render();

      expect(element.querySelector('h1')?.textContent?.trim()).toBe('Task Manager');
      expect(labelsIn(element)).toEqual(['Log in', 'Sign up']);
      expect(action(element, 'login').getAttribute('href')).toBe('/login');
      expect(action(element, 'register').getAttribute('href')).toBe('/register');
      expect(menuTrigger()).toBeNull();
    });

    it('shows "Tasks", the display name and "Log out" to signed-in users', async () => {
      await render({ signedIn: true });

      expect(element.textContent).toContain('Ana Pérez');
      expect(labelsIn(element)).toEqual(['Tasks', 'Log out']);
      expect(action(element, 'tasks').getAttribute('href')).toBe('/tasks');
      expect(element.textContent).not.toContain('Log in');
      expect(element.textContent).not.toContain('Sign up');
    });

    it('ends the session on "Log out"', async () => {
      await render({ signedIn: true });
      const end = vi.spyOn(TestBed.inject(AuthStore), 'end');

      action(element, 'logout').click();

      expect(end).toHaveBeenCalledExactlyOnceWith('logout');
    });

    it('updates when the session ends', async () => {
      await render({ signedIn: true });

      TestBed.inject(AuthStore).end('logout');
      await fixture.whenStable();

      expect(labelsIn(element)).toEqual(['Log in', 'Sign up']);
      expect(element.textContent).not.toContain('Ana Pérez');
    });
  });

  describe('on a screen 600px wide or narrower', () => {
    it('watches that breakpoint', async () => {
      await render({ compact: true });

      expect(observe).toHaveBeenCalledWith('(max-width: 600px)');
    });

    it('moves the anonymous actions into a menu', async () => {
      await render({ compact: true });

      expect(labelsIn(element)).toEqual([]);
      expect(labelsIn(await openMenu())).toEqual(['Log in', 'Sign up']);
    });

    it('moves "Tasks", the display name and "Log out" into a menu', async () => {
      await render({ signedIn: true, compact: true });

      expect(labelsIn(element)).toEqual([]);
      const panel = await openMenu();
      expect(panel.textContent).toContain('Ana Pérez');
      expect(labelsIn(panel)).toEqual(['Tasks', 'Log out']);
      expect(action(panel, 'tasks').getAttribute('href')).toBe('/tasks');
    });

    it('ends the session on "Log out" from the menu', async () => {
      await render({ signedIn: true, compact: true });
      const end = vi.spyOn(TestBed.inject(AuthStore), 'end');

      action(await openMenu(), 'logout').click();

      expect(end).toHaveBeenCalledExactlyOnceWith('logout');
    });

    it('follows the screen width as it changes', async () => {
      await render({ compact: true });

      breakpoint.next({ matches: false });
      await fixture.whenStable();

      expect(menuTrigger()).toBeNull();
      expect(labelsIn(element)).toEqual(['Log in', 'Sign up']);
    });
  });
});
