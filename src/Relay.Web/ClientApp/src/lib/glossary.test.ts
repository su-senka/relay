import { describe, expect, it } from 'vitest';
import { AssignmentState } from '../api/contracts';
import { assignmentStateLabel, closedFactLabel, stateLabels } from './format';
import { historyFieldText } from './historyFormat';

/**
 * The glossary: task · sub-task · parent task, the states
 * exactly as decided, and no "Closed" state. The scan reads every source file but the tests,
 * comments included: one wording, wherever a person or a developer reads it.
 */
const sources = import.meta.glob<string>(['../**/*.{ts,tsx}', '!../**/*.test.{ts,tsx}'], {
  query: '?raw',
  import: 'default',
  eager: true,
});

const banned = /\bsubordinate\b|\bsuperior task|['"]Closed['"]/i;

describe('glossary', () => {
  it('scans the sources', () => {
    expect(Object.keys(sources).length).toBeGreaterThan(50);
  });

  it('no source uses "Closed", "subordinate" or "superior task"', () => {
    const hits = Object.entries(sources).flatMap(([file, text]) =>
      text.split('\n').flatMap((line, i) => (banned.test(line) ? [`${file}:${i + 1}: ${line.trim()}`] : [])),
    );
    expect(hits).toEqual([]);
  });

  it('names the states exactly', () => {
    expect(Object.values(stateLabels).sort()).toEqual(['Canceled', 'Completed', 'In review', 'Ongoing', 'Overdue']);
    expect(assignmentStateLabel({ state: AssignmentState.Canceled, canceledByAncestor: { id: 1 } })).toBe('Canceled with parent task');
  });

  it('names the closing date by how the task closed', () => {
    expect(closedFactLabel(AssignmentState.Completed)).toBe('Completed');
    expect(closedFactLabel(AssignmentState.Canceled)).toBe('Canceled');

    const closed = { field: 'DateClosed', from: null, to: '2026-05-01T00:00:00', fromLabel: null, toLabel: null };
    const state = (to: string) => ({ field: 'State', from: 'Ongoing', to, fromLabel: null, toLabel: null });
    expect(historyFieldText(closed, [state('Completed'), closed]).label).toBe('Completed on');
    expect(historyFieldText(closed, [state('Canceled'), closed]).label).toBe('Canceled on');
    expect(historyFieldText(closed).label).toBe('Completed / canceled on');
  });
});
