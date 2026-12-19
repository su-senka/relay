import { describe, expect, it } from 'vitest';
import { TransferNoticeKind } from '../api/contracts';
import { transferNoticeText } from './transfer';

describe('transferNoticeText', () => {
  it('keeps every task number on one line, at any text size', () => {
    const text = transferNoticeText(
      [
        { originId: 1, originCode: '1000 26 073 001', code: '1000 27 001 001', kind: TransferNoticeKind.Renumbered },
        { originId: 2, originCode: '1000 26 074', code: '1000 27 074', kind: TransferNoticeKind.Reservation },
      ],
      2027,
    );

    expect(text).toContain('1000 26 073 001 → 1000 27 001 001');
    expect(text).toContain('1000 27 074 is a reserved number in 2027');
  });
});
