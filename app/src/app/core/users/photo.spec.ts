import { environment } from '../../../environments/environment';
import { PHOTO_MAX_BYTES, photoProblem, photoUrl } from './photo';

describe('photoUrl', () => {
  it('points at the photo endpoint, with the version as a cache key', () => {
    expect(photoUrl({ id: 'user-1', photoVersion: 'abc123' })).toBe(
      `${environment.apiUrl}/users/user-1/photo?v=abc123`,
    );
  });

  it('is null for a user without a photo, and for no user at all', () => {
    expect(photoUrl({ id: 'user-1', photoVersion: null })).toBeNull();
    expect(photoUrl(null)).toBeNull();
    expect(photoUrl(undefined)).toBeNull();
  });
});

describe('photoProblem', () => {
  function file(type: string, size: number): File {
    return new File([new Uint8Array(size)], 'photo', { type });
  }

  it.each(['image/jpeg', 'image/png', 'image/webp'])('accepts %s', (type) => {
    expect(photoProblem(file(type, 1024))).toBeNull();
  });

  it.each(['image/gif', 'image/svg+xml', 'application/pdf', ''])('rejects "%s"', (type) => {
    expect(photoProblem(file(type, 1024))).toContain('JPEG, PNG or WebP');
  });

  it('accepts an image of exactly 2 MB and rejects a larger one', () => {
    expect(photoProblem(file('image/png', PHOTO_MAX_BYTES))).toBeNull();
    expect(photoProblem(file('image/png', PHOTO_MAX_BYTES + 1))).toContain('2 MB');
  });
});
