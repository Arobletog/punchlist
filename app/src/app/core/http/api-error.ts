import { HttpErrorResponse } from '@angular/common/http';

/** An API failure reduced to what the UI needs: one message and optional per-field messages. */
export interface ApiError {
  message: string;
  /** Keyed by form control name (camelCase), e.g. `{ title: 'Title is required.' }`. */
  fieldErrors: Record<string, string>;
  /** Machine-readable reason from the API, e.g. `auth.email_not_confirmed`. Null when there is none. */
  code: string | null;
}

/** Shape of the RFC 7807 problem responses returned by the API. */
interface ProblemDetails {
  title?: string;
  code?: string;
  errors?: Record<string, string[]>;
}

const UNREACHABLE_MESSAGE = 'Cannot reach the server. Check that the API is running and try again.';
const UNEXPECTED_MESSAGE = 'Something went wrong. Please try again.';

export function toApiError(error: unknown): ApiError {
  if (!(error instanceof HttpErrorResponse)) {
    return { message: UNEXPECTED_MESSAGE, fieldErrors: {}, code: null };
  }

  if (error.status === 0) {
    return { message: UNREACHABLE_MESSAGE, fieldErrors: {}, code: null };
  }

  const problem = (error.error ?? {}) as ProblemDetails;
  const fieldErrors: Record<string, string> = {};

  for (const [field, messages] of Object.entries(problem.errors ?? {})) {
    if (messages.length > 0) {
      fieldErrors[toCamelCase(field)] = messages[0];
    }
  }

  return {
    message: problem.title ?? UNEXPECTED_MESSAGE,
    fieldErrors,
    code: problem.code ?? null,
  };
}

/**
 * The message to show for a failure. A validation problem only carries a generic title, so its
 * first field message is used when no form control will display it.
 */
export function describeApiError(error: unknown): string {
  const apiError = toApiError(error);

  return Object.values(apiError.fieldErrors)[0] ?? apiError.message;
}

/** The API reports fields in PascalCase (`DueDate`); form controls use camelCase (`dueDate`). */
function toCamelCase(value: string): string {
  return value.charAt(0).toLowerCase() + value.slice(1);
}
