import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import type { HistoryFieldChange } from '../api/contracts';
import { FieldLine } from './ChangeHistory';

const field = (from: string | null, to: string | null): HistoryFieldChange => ({
  field: 'Name',
  from,
  to,
  fromLabel: null,
  toLabel: null,
});

describe('ChangeHistory FieldLine', () => {
  it('marks the superseded value as <del> with a hidden "was" prefix', () => {
    const f = field('Old name', 'New name');
    const { container } = render(<FieldLine field={f} fields={[f]} />);

    const del = container.querySelector('del');
    expect(del).not.toBeNull();
    expect(del).toHaveTextContent('was: Old name');
    expect(screen.getByText('New name').closest('del')).toBeNull();
  });

  it('has no <del> when there is no new value', () => {
    const f = field('Jen hodnota', null);
    const { container } = render(<FieldLine field={f} fields={[f]} />);

    expect(container.querySelector('del')).toBeNull();
    expect(screen.queryByText(/was:/)).toBeNull();
  });
});
