import { provideSignalFormsConfig } from '@angular/forms/signals';

/**
 * Classes for styles/form-validation.css. Only pages with forms provide this, so the public pages do not load
 * the forms library.
 */
export const FIELD_STATUS_CLASSES = provideSignalFormsConfig({
  classes: {
    'ng-touched': ({ state }) => state().touched(),
    'ng-valid': ({ state }) => state().valid(),
    'ng-invalid': ({ state }) => state().invalid()
  }
});
