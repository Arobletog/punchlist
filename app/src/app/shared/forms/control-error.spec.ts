import { FormControl, Validators } from '@angular/forms';
import { applyServerErrors, controlError } from './control-error';

describe('controlError', () => {
  it('stays silent until the user has interacted with the control', () => {
    const control = new FormControl('', Validators.required);

    expect(controlError(control, 'Title')).toBeNull();

    control.markAsTouched();

    expect(controlError(control, 'Title')).toBe('Title is required.');
  });

  it('returns null for a valid control', () => {
    const control = new FormControl('value', Validators.required);
    control.markAsTouched();

    expect(controlError(control, 'Title')).toBeNull();
  });

  it('describes length and format errors', () => {
    const short = new FormControl('abc', Validators.minLength(8));
    const long = new FormControl('abcdef', Validators.maxLength(3));
    const email = new FormControl('nope', Validators.email);
    [short, long, email].forEach((control) => control.markAsDirty());

    expect(controlError(short, 'Password')).toBe('Password must be at least 8 characters.');
    expect(controlError(long, 'Title')).toBe('Title must be at most 3 characters.');
    expect(controlError(email, 'Email')).toBe('Enter a valid email address.');
  });
});

describe('applyServerErrors', () => {
  it('shows the API message on the matching control and ignores unknown fields', () => {
    const controls = { title: new FormControl('x') };

    applyServerErrors(controls, { title: 'Title is taken.', unknown: 'Ignored.' });

    expect(controlError(controls.title, 'Title')).toBe('Title is taken.');
  });
});
