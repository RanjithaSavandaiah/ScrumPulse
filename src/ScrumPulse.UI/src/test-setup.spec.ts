// Fails a test that logs an unexpected warning or error.

let capturedConsoleErrors: string[] = [];
let capturedConsoleWarnings: string[] = [];

const originalConsoleError = console.error;
const originalConsoleWarn = console.warn;

beforeAll(() => {
  console.error = (...args: any[]) => {
    capturedConsoleErrors.push(args.map(argumentItem => typeof argumentItem === 'object' ? JSON.stringify(argumentItem) : String(argumentItem)).join(' '));
    originalConsoleError.apply(console, args);
  };

  console.warn = (...args: any[]) => {
    capturedConsoleWarnings.push(args.map(argumentItem => typeof argumentItem === 'object' ? JSON.stringify(argumentItem) : String(argumentItem)).join(' '));
    originalConsoleWarn.apply(console, args);
  };
});

afterEach(() => {
  if (capturedConsoleErrors.length > 0) {
    const errs = [...capturedConsoleErrors];
    capturedConsoleErrors = [];
    fail(`[CI/CD Sentinel] Unhandled console.error was introduced in unit test:\n${errs.join('\n')}`);
  }

  if (capturedConsoleWarnings.length > 0) {
    const warns = [...capturedConsoleWarnings];
    capturedConsoleWarnings = [];
    fail(`[CI/CD Sentinel] Unhandled console.warn was introduced in unit test:\n${warns.join('\n')}`);
  }
});

afterAll(() => {
  console.error = originalConsoleError;
  console.warn = originalConsoleWarn;
});
