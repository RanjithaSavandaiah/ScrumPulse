export const DEMO_KEY = 'scrumpulse.demo';

/** Choices made in the demo end with the tab, and never replace those for the real squad. */
export function choiceStorage(): Storage {
  return sessionStorage.getItem(DEMO_KEY) ? sessionStorage : localStorage;
}
