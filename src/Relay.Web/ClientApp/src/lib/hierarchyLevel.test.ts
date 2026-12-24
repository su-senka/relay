import { describe, expect, it } from 'vitest';
import { AssignmentState, type HierarchyNode } from '../api/contracts';
import { activeFilterCount, applyLevelView, defaultLevelView, nodeStatus, type LevelView } from './hierarchyLevel';

const now = new Date('2026-11-02T12:00:00');

function node(id: number, over: Partial<HierarchyNode> = {}): HierarchyNode {
  return {
    id, rootId: 1, parentId: 1, level: 1, code: `1000 26 001 ${String(id).padStart(2, '0')}`, name: `Task ${id}`,
    percentFinished: 0, dateStarted: '2026-01-01T00:00:00', dateOfExpectedCompletion: '2026-12-31T00:00:00',
    solverList: [], state: AssignmentState.Ongoing, canEdit: true, canEditTooltip: '', linkCount: 0, hasChildren: false, ...over,
  };
}

const view = (over: Partial<LevelView> = {}): LevelView => ({ ...defaultLevelView, ...over });
const ids = (nodes: HierarchyNode[], v: LevelView, keep: number[] = []) =>
  applyLevelView(nodes, v, new Set(keep), now).map((r) => r.node.id);

describe('hierarchy level sort and filter', () => {
  it('calls a past-deadline ongoing task Overdue, like Tasks', () => {
    expect(nodeStatus(node(1, { dateOfExpectedCompletion: '2026-11-01T00:00:00' }), now)).toBe('overdue');
    expect(nodeStatus(node(1), now)).toBe('ongoing');
    expect(nodeStatus(node(1, { state: AssignmentState.InReview, dateOfExpectedCompletion: '2026-01-01T00:00:00' }), now)).toBe('review');
  });

  it('defaults to Number ↑, numeric-aware', () => {
    const nodes = [node(10), node(2), node(1)];
    expect(ids(nodes, view())).toEqual([1, 2, 10]);
    expect(ids(nodes, view({ descending: true }))).toEqual([10, 2, 1]);
  });

  it('sorts by each key, ties falling back to Number', () => {
    const a = node(1, { name: 'Fourth', percentFinished: 50, dateStarted: '2026-03-01T00:00:00', dateOfExpectedCompletion: '2026-12-01T00:00:00' });
    const b = node(2, { name: 'Alfa', percentFinished: 10, dateStarted: '2026-02-01T00:00:00', dateOfExpectedCompletion: '2026-12-31T00:00:00', state: AssignmentState.Completed });
    const c = node(3, { name: 'Beta', percentFinished: 10, dateStarted: '2026-01-01T00:00:00', dateOfExpectedCompletion: '2026-10-01T00:00:00' });
    expect(ids([a, b, c], view({ sort: 'name' }))).toEqual([2, 3, 1]);
    expect(ids([a, b, c], view({ sort: 'started' }))).toEqual([3, 2, 1]);
    expect(ids([a, b, c], view({ sort: 'due' }))).toEqual([3, 1, 2]);
    expect(ids([a, b, c], view({ sort: 'percent' }))).toEqual([2, 3, 1]);
    expect(ids([a, b, c], view({ sort: 'state' }))).toEqual([1, 3, 2]); // ongoing, overdue, completed
  });

  it('filters by State, text (no diacritics, number without spaces) and Due from–do', () => {
    const late = node(1, { name: 'Café forecasts', dateOfExpectedCompletion: '2026-10-15T00:00:00' });
    const open = node(2, { name: 'Logistics', dateOfExpectedCompletion: '2026-11-30T00:00:00' });
    const done = node(3, { name: 'Warehouses', state: AssignmentState.Completed });
    const all = [late, open, done];
    expect(ids(all, view({ states: ['overdue', 'completed'] }))).toEqual([1, 3]);
    expect(ids(all, view({ q: 'cafe f' }))).toEqual([1]);
    expect(ids(all, view({ q: '2600102' }))).toEqual([2]);
    expect(ids(all, view({ from: '2026-10-15', to: '2026-11-30' }))).toEqual([1, 2]);
    expect(activeFilterCount(view({ states: ['ongoing'], q: 'x', to: '2026-01-01' }))).toBe(3);
  });

  it('keeps a node on the path to the current task, marked, even when filtered out', () => {
    const rows = applyLevelView([node(1), node(2, { state: AssignmentState.Completed })], view({ states: ['completed'] }), new Set([1]), now);
    expect(rows.map((r) => [r.node.id, r.outsideFilter])).toEqual([[1, true], [2, false]]);
  });
});
