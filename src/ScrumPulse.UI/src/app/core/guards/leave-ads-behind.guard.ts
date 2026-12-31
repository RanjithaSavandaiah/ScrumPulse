import { DOCUMENT, inject } from '@angular/core';
import { CanActivateFn } from '@angular/router';

/** A full page load, so the ad script does not stay loaded next to employee data. */
export const leaveAdsBehind: CanActivateFn = (_route, state) => {
  const document = inject(DOCUMENT);
  if (!document.querySelector('script[src*="adsbygoogle"]')) return true;

  document.location.assign(state.url);
  return false;
};
