import { environment } from '../../../environments/environment';
import { User } from '../models/auth.models';

/** Mirrors the API rules, so most mistakes are caught before anything is uploaded. */
export const PHOTO_MAX_BYTES = 2 * 1024 * 1024;
export const PHOTO_ACCEPTED_TYPES = ['image/jpeg', 'image/png', 'image/webp'];

/**
 * Address of a user's photo, or null when they have none. The version is part of the URL, so the
 * browser can cache a photo forever and still shows a new one right after an upload.
 */
export function photoUrl(
  user: Pick<User, 'id' | 'photoVersion'> | null | undefined,
): string | null {
  return user?.photoVersion
    ? `${environment.apiUrl}/users/${user.id}/photo?v=${encodeURIComponent(user.photoVersion)}`
    : null;
}

/** Returns why a file cannot be used as a photo, or null when it can. */
export function photoProblem(file: File): string | null {
  if (!PHOTO_ACCEPTED_TYPES.includes(file.type)) {
    return 'The photo must be a JPEG, PNG or WebP image.';
  }

  if (file.size > PHOTO_MAX_BYTES) {
    return 'The photo must not be larger than 2 MB.';
  }

  return null;
}
