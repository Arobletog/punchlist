import { HttpErrorResponse } from '@angular/common/http';
import { describeApiError, toApiError } from './api-error';

describe('toApiError', () => {
  it('uses the problem title as the message', () => {
    const error = new HttpErrorResponse({ status: 409, error: { title: 'Email already used.' } });

    expect(toApiError(error)).toEqual({
      message: 'Email already used.',
      fieldErrors: {},
      code: null,
    });
  });

  it('maps validation errors to camelCase control names, keeping the first message', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: {
        title: 'One or more validation errors occurred.',
        errors: {
          DueDate: ['Due date cannot be in the past.', 'Second message'],
          Title: ['Required.'],
        },
      },
    });

    expect(toApiError(error).fieldErrors).toEqual({
      dueDate: 'Due date cannot be in the past.',
      title: 'Required.',
    });
  });

  it('keeps the machine-readable code of the problem', () => {
    const error = new HttpErrorResponse({
      status: 403,
      error: {
        title: 'Confirm your email address before signing in.',
        code: 'auth.email_not_confirmed',
      },
    });

    expect(toApiError(error).code).toBe('auth.email_not_confirmed');
  });

  it('explains that the server is unreachable when there is no HTTP status', () => {
    const error = new HttpErrorResponse({ status: 0 });

    expect(toApiError(error).message).toContain('Cannot reach the server');
  });

  it('falls back to a generic message for responses without a body and for non-HTTP errors', () => {
    const generic = 'Something went wrong. Please try again.';

    expect(toApiError(new HttpErrorResponse({ status: 500 })).message).toBe(generic);
    expect(toApiError(new Error('boom')).message).toBe(generic);
  });
});

describe('describeApiError', () => {
  it('prefers the first field message of a validation problem over its generic title', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: {
        title: 'One or more validation errors occurred.',
        errors: { Photo: ['The photo must be a JPEG, PNG or WebP image.'] },
      },
    });

    expect(describeApiError(error)).toBe('The photo must be a JPEG, PNG or WebP image.');
  });

  it('uses the problem title when there are no field messages', () => {
    const error = new HttpErrorResponse({
      status: 404,
      error: { title: 'The user no longer exists.' },
    });

    expect(describeApiError(error)).toBe('The user no longer exists.');
  });
});
