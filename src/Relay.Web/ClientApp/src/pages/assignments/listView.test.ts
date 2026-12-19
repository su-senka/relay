import { describe, expect, it } from 'vitest';
import { AssignmentParticipation, AssignmentStateFilter, ListAssignmentsSortField } from '../../api/contracts';
import { activeFilterCount, emptyView, isFiltered, parseView, toParams, toRequest, type SortDefault } from './listView';

describe('list view', () => {
  it('round-trips through the URL', () => {
    const view = {
      ...emptyView,
      q: 'budget',
      state: AssignmentStateFilter.Overdue,
      solver: { guid: 'g1', displayName: 'Jordan Lee', username: '', email: '' },
      categories: [3, 5],
      from: '2026-01-01',
      sortBy: ListAssignmentsSortField.DateOfExpectedCompletion,
      sortDescending: true,
      subs: true,
      codePrefix: '26 111',
      team: 7,
    };

    expect(parseView(toParams(view))).toEqual(view);
    expect(toParams(view).get('grp')).toBe('7');
    expect(toRequest(view, 2, 2026, { skip: 0, take: 50 }).teamId).toBe(7);
  });

  it('starts the sub-task toggle where the page says, and writes it only when it differs', () => {
    const personal = { sortBy: ListAssignmentsSortField.Code, sortDescending: false, subs: true };
    expect(parseView(new URLSearchParams(''), personal).subs).toBe(true);
    expect(parseView(new URLSearchParams('sub=0'), personal).subs).toBe(false);
    expect(parseView(new URLSearchParams('')).subs).toBe(false);
    expect(toParams({ ...emptyView, subs: true }, personal).toString()).toBe('');
    expect(toParams({ ...emptyView, subs: true }).toString()).toBe('sub=1');
  });

  it('keeps a clean list at a clean URL', () => {
    expect(toParams(emptyView).toString()).toBe('');
  });

  it('still reads the links other pages already use', () => {
    expect(parseView(new URLSearchParams('s=4')).state).toBe(AssignmentStateFilter.Overdue);
    expect(parseView(new URLSearchParams('ctr=7')).sections).toEqual([7]);
    expect(parseView(new URLSearchParams('n=audit')).q).toBe('audit');
    expect(parseView(new URLSearchParams('s=0,4')).state).toBe(AssignmentStateFilter.Ongoing);
    expect(parseView(new URLSearchParams('s=99')).state).toBeNull();
  });

  it('counts what sits behind Filters, not search or the segment', () => {
    expect(activeFilterCount({ ...emptyView, q: 'x', state: AssignmentStateFilter.Ongoing })).toBe(0);
    expect(activeFilterCount({ ...emptyView, state: AssignmentStateFilter.Canceled, tags: [1], to: '2026-12-31' })).toBe(2);
    expect(activeFilterCount({ ...emptyView, codePrefix: '26', subs: true })).toBe(1);
    // Personal: the state and role are the tiles' picks, not a filter behind Filters.
    const picked = { ...emptyView, picks: [{ participation: AssignmentParticipation.Responsible, state: null }] };
    expect(activeFilterCount(picked)).toBe(0);
    expect(isFiltered(picked)).toBe(true);
  });

  describe('Personal tile picks', () => {
    const personal: SortDefault = { sortBy: ListAssignmentsSortField.Code, sortDescending: false, withPicks: true };
    const R = AssignmentParticipation.Responsible;
    const C = AssignmentParticipation.Coworking;
    const S = AssignmentStateFilter;

    it('round-trips through `sel`, a whole tile with an empty state', () => {
      const view = parseView(new URLSearchParams('sel=2:,1:4,:1'), personal);
      expect(view.picks).toEqual([
        { participation: R, state: null },
        { participation: C, state: S.Overdue },
        { participation: null, state: S.Completed },
      ]);
      expect(view.state).toBeNull();
      expect(toParams(view, personal).get('sel')).toBe('2:,1:4,:1');
    });

    it('drops what it cannot read and repeats', () => {
      expect(parseView(new URLSearchParams('sel=2:,9:,2:7,x,2:1:1,2:'), personal).picks).toEqual([{ participation: R, state: null }]);
    });

    it('reads older links: `r` with `s` is one pick, `s` alone picks the state in every tile', () => {
      expect(parseView(new URLSearchParams('r=2&s=4'), personal).picks).toEqual([{ participation: R, state: S.Overdue }]);
      expect(parseView(new URLSearchParams('part=1'), personal).picks).toEqual([{ participation: C, state: null }]);
      const everyTile = parseView(new URLSearchParams('s=4'), personal).picks;
      expect(everyTile).toHaveLength(6);
      expect(everyTile.every((p) => p.state === S.Overdue)).toBe(true);
      expect(everyTile.map((p) => p.participation)).toContain(null);
    });

    it('is not read on the other lists, where `s` stays the state', () => {
      const view = parseView(new URLSearchParams('s=4&sel=2:'));
      expect(view.picks).toEqual([]);
      expect(view.state).toBe(S.Overdue);
    });
  });

  it('asks the server for number order by default, and leaves the state out for counts', () => {
    const view = { ...emptyView, state: AssignmentStateFilter.Completed };
    expect(toRequest(view, 1, 2026, { skip: 0, take: 50 }).sortBy).toBe(ListAssignmentsSortField.Code);
    expect(toRequest(view, 1, 2026, { skip: 0, take: 50 }).states).toEqual([AssignmentStateFilter.Completed]);
    expect(toRequest(view, 1, 2026, { skip: 0, take: 0 }, false).states).toEqual([]);
  });
});
