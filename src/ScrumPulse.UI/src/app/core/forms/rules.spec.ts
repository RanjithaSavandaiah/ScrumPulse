import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { form } from '@angular/forms/signals';
import { firstError, webLink } from './rules';

describe('webLink', () => {
  const check = (link: string) => TestBed.runInInjectionContext(() => firstError(form(signal({ link }), path => webLink(path.link, 'Slides'))));

  it('accepts web addresses and an empty field', () => {
    expect(['', '  ', 'https://example.com/slides', ' http://example.com '].map(check)).toEqual([null, null, null, null]);
  });

  it('refuses everything a browser would run or open differently', () => {
    for (const link of ['javascript:alert(1)', 'data:text/html,x', 'file:///c:/x', 'example.com', 'https://']) {
      expect(check(link)).toBe('Slides must be a full web address, starting with https://');
    }
  });
});
