import { FieldTree, LogicFn, MIN, MIN_DATE, SchemaPath, max, metadata, min, required, validate } from '@angular/forms/signals';

interface TextLimits {
  min?: number;
  max: number;
  mandatory?: boolean;
}

/** The server trims texts, so only spaces counts as empty. */
export function mandatory(path: SchemaPath<string>, message: string, when: LogicFn<string, boolean> = () => true): void {
  required(path, { when, message });
  validate(path, context =>
    context.value() && !context.value().trim() && when(context) ? { kind: 'required', message } : undefined
  );
}

/** Spaces at the start and end do not count. */
export function text(path: SchemaPath<string>, label: string, limits: TextLimits): void {
  if (limits.mandatory) mandatory(path, `${label} is mandatory`);

  validate(path, ({ value }) => {
    const length = value().trim().length;

    if (length > 0 && limits.min && length < limits.min) {
      return { kind: 'minLength', message: `${label} must be at least ${limits.min} characters` };
    }
    return length > limits.max ? { kind: 'maxLength', message: `${label} cannot exceed ${limits.max} characters` } : undefined;
  });
}

/** Links are shown to the whole squad, so only web addresses are accepted. */
export function webLink(path: SchemaPath<string>, label: string): void {
  validate(path, ({ value }) => {
    const link = value().trim();
    if (!link || (URL.canParse(link) && /^https?:$/.test(new URL(link).protocol))) return undefined;
    return { kind: 'link', message: `${label} must be a full web address, starting with https://` };
  });
}

export function numberBetween<T extends number | null>(path: SchemaPath<T>, from: number, to: number, message: string): void {
  min(path, from, { message });
  max(path, to, { message });
  validate(path, ({ value }) => {
    const entered = Number(value());
    return entered >= from && entered <= to ? undefined : { kind: 'range', message };
  });
}

/** Dates are texts such as 2026-03-31, which sort by date. */
export function notBefore(path: SchemaPath<string>, start: SchemaPath<string>, message: string): void {
  metadata(path as unknown as SchemaPath<Date | null>, MIN, () => MIN_DATE);
  metadata(path, MIN_DATE, ({ valueOf }) => (valueOf(start) ? new Date(valueOf(start)) : undefined));
  validate(path, ({ value, valueOf }) =>
    value() && value() < valueOf(start) ? { kind: 'notBefore', message } : undefined
  );
}

/** The first error from top to bottom. */
export function firstError<T>(fields: FieldTree<T>): string | null {
  const [error] = fields().errorSummary();
  return error ? (error.message ?? 'One of the fields contains something that cannot be read.') : null;
}
