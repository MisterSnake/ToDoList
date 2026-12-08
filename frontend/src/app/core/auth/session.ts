/** The signed-in user's identity. */
export interface SessionUser {
  id: string;
  displayName: string;
}

/** What a successful login returns, and what is kept while signed in. */
export interface Session {
  accessToken: string;
  /** ISO 8601 timestamp. */
  expiresAt: string;
  user: SessionUser;
}

export const SESSION_STORAGE_KEY = 'taskmanager.session';

export function isExpired(session: Session, now = Date.now()): boolean {
  return Date.parse(session.expiresAt) <= now;
}

/**
 * The stored session, or null when there is none worth keeping: missing, malformed or expired. Session storage
 * survives a reload and is discarded when the tab closes.
 */
export function readSession(now = Date.now()): Session | null {
  const session = parse(sessionStorage.getItem(SESSION_STORAGE_KEY));

  return session && !isExpired(session, now) ? session : null;
}

export function writeSession(session: Session | null): void {
  if (session) {
    sessionStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(session));
  } else {
    sessionStorage.removeItem(SESSION_STORAGE_KEY);
  }
}

function parse(stored: string | null): Session | null {
  try {
    const value: unknown = JSON.parse(stored ?? 'null');
    return isSession(value) ? value : null;
  } catch {
    return null;
  }
}

function isSession(value: unknown): value is Session {
  const session = value as Partial<Session> | null;

  return (
    isText(session?.accessToken) &&
    isText(session.expiresAt) &&
    !Number.isNaN(Date.parse(session.expiresAt)) &&
    isText(session.user?.id) &&
    typeof session.user.displayName === 'string'
  );
}

function isText(value: unknown): value is string {
  return typeof value === 'string' && value !== '';
}
