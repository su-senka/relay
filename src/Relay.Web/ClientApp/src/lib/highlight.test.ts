import { describe, expect, it } from 'vitest';
import { matchRanges } from './highlight';

describe('matchRanges', () => {
  it('ignores case and accents, and keeps the ranges in the original text', () => {
    const text = 'Café and CAFE';
    expect(matchRanges(text, 'cafe').map(([a, b]) => text.slice(a, b))).toEqual(['Café', 'CAFE']);
  });

  it('matches a number without spaces on either side', () => {
    const text = '1000 26 001 002';
    expect(matchRanges(text, '26001', true).map(([a, b]) => text.slice(a, b))).toEqual(['26 001']);
    expect(matchRanges(text, '26 0010', true).map(([a, b]) => text.slice(a, b))).toEqual(['26 001 0']);
  });

  it('finds nothing for an empty term or text that is not there', () => {
    expect(matchRanges('Audit', '  ')).toEqual([]);
    expect(matchRanges('Audit', 'plan')).toEqual([]);
  });
});
