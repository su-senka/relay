import { describe, expect, it } from 'vitest';
import { addedInformedMessage } from './mentions';

describe('addedInformedMessage', () => {
  it('names everyone a mention added', () =>
    expect(addedInformedMessage(['Alex Reed', 'Jordan Lee'])).toBe('Added as Informed: Alex Reed, Jordan Lee'));

  it('says nothing when nobody was added', () => {
    expect(addedInformedMessage([])).toBeNull();
    expect(addedInformedMessage(undefined)).toBeNull();
    expect(addedInformedMessage(null)).toBeNull();
  });
});
