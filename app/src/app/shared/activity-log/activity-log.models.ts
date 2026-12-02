/**
 * Types and helpers of the activity log view. Nothing in this folder imports from the rest of the
 * application, so the folder can be copied into another Angular app (or moved into a library) as is.
 */

export const ACTIVITY_ACTIONS = ['Created', 'Updated', 'Deleted', 'SignedIn'] as const;

export type ActivityAction = (typeof ACTIVITY_ACTIONS)[number];

export const ACTIVITY_ACTION_LABELS: Record<ActivityAction, string> = {
  Created: 'Created',
  Updated: 'Updated',
  Deleted: 'Deleted',
  SignedIn: 'Signed in',
};

/** One line of the log, as the view needs it. The optional fields may be null or simply missing. */
export interface ActivityRecord {
  id: string;
  /** ISO 8601 date and time. */
  occurredAt: string;
  action: ActivityAction;
  /** Kind of record, e.g. "Task". */
  entityType: string;
  entityId?: string | null;
  /** What identifies the record: a task's title, a user's email. */
  summary: string;
  /** For updates: the fields that changed, e.g. "title, status". */
  changes?: string | null;
  actorId?: string | null;
  /** The user name of whoever did it; empty when nobody was signed in. */
  actorName?: string | null;
  ipAddress?: string | null;
  /** For example "Chrome 131". */
  browser?: string | null;
  /** For example "Windows 10/11". */
  operatingSystem?: string | null;
  /** Desktop, Mobile, Tablet, Bot or Other. */
  deviceType?: string | null;
  /** ISO 3166-1 alpha-2, e.g. "CR". */
  countryCode?: string | null;
  /** The raw User-Agent header. */
  userAgent?: string | null;
}

export interface ActivityFilter {
  action: ActivityAction | null;
  entityType: string | null;
}

export const NO_ACTIVITY_FILTER: ActivityFilter = { action: null, entityType: null };

/** A record as a sentence: "<actor> <verb> <target>". */
export interface ActivitySentence {
  actor: string;
  verb: string;
  /** The record the sentence is about; null when the actor is the subject ("… signed in"). */
  target: string | null;
}

export function describeActivity(entry: ActivityRecord): ActivitySentence {
  const kind = entry.entityType.toLowerCase();

  if (entry.action === 'SignedIn') {
    return { actor: entry.actorName ?? entry.summary, verb: 'signed in', target: null };
  }

  // Nobody is signed in while registering, so the new user is the one who acted.
  if (entry.action === 'Created' && entry.entityType === 'User' && !entry.actorName) {
    return { actor: entry.summary, verb: 'registered', target: null };
  }

  // A user changing their own account (or opening their confirmation link, when nobody is signed in).
  const isOwnAccount =
    entry.entityType === 'User' &&
    (!entry.actorName || (!!entry.actorId && entry.actorId === entry.entityId));

  if (entry.action === 'Updated' && isOwnAccount) {
    return { actor: entry.actorName ?? entry.summary, verb: 'updated their account', target: null };
  }

  const verbs: Record<ActivityAction, string> = {
    Created: 'created',
    Updated: 'updated',
    Deleted: 'deleted',
    SignedIn: 'signed in',
  };

  return {
    actor: entry.actorName ?? 'Someone not signed in',
    verb: `${verbs[entry.action]} ${kind}`,
    target: entry.summary,
  };
}

/** The country's name in the given language, e.g. "Costa Rica" for "CR". */
export function countryName(code: string | null | undefined, locale = 'en'): string | null {
  if (!code || !/^[A-Za-z]{2}$/.test(code)) {
    return null;
  }

  try {
    return (
      new Intl.DisplayNames([locale], { type: 'region' }).of(code.toUpperCase()) ??
      code.toUpperCase()
    );
  } catch {
    return code.toUpperCase();
  }
}

/** Addresses of the machine itself or of a private network: they belong to no country. */
export function isLocalAddress(ip: string | null | undefined): boolean {
  if (!ip) {
    return false;
  }

  const address = ip.toLowerCase();

  return (
    address === '::1' ||
    address.startsWith('127.') ||
    address.startsWith('10.') ||
    address.startsWith('192.168.') ||
    address.startsWith('169.254.') ||
    /^172\.(1[6-9]|2\d|3[01])\./.test(address) ||
    /^f[cd][0-9a-f]{2}:/.test(address) ||
    address.startsWith('fe80:')
  );
}

const UNITS: [Intl.RelativeTimeFormatUnit, number][] = [
  ['year', 365 * 24 * 60 * 60],
  ['month', 30 * 24 * 60 * 60],
  ['day', 24 * 60 * 60],
  ['hour', 60 * 60],
  ['minute', 60],
];

/** "5 minutes ago", "yesterday", "2 months ago". */
export function timeAgo(isoDate: string, now: Date = new Date(), locale = 'en'): string {
  const seconds = Math.round((new Date(isoDate).getTime() - now.getTime()) / 1000);
  const format = new Intl.RelativeTimeFormat(locale, { numeric: 'auto' });

  for (const [unit, size] of UNITS) {
    if (Math.abs(seconds) >= size) {
      return format.format(Math.round(seconds / size), unit);
    }
  }

  return 'just now';
}

const DEVICE_ICONS: Record<string, string> = {
  Desktop: 'bi-laptop',
  Mobile: 'bi-phone',
  Tablet: 'bi-tablet',
  Bot: 'bi-robot',
  Other: 'bi-terminal',
};

export function deviceIcon(deviceType: string | null | undefined): string {
  return DEVICE_ICONS[deviceType ?? ''] ?? 'bi-question-circle';
}
