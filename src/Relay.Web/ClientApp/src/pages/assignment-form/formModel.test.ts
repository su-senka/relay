import { afterEach, describe, expect, it, vi } from 'vitest';
import { AssignmentState, type AssignmentDetail } from '../../api/contracts';
import { fieldOrder, fingerprint, nameError, newValues, scheduleError, validate } from './formModel';

const person = { guid: 'g', displayName: 'Jordan', username: '', email: '' };

function detail(over: Partial<AssignmentDetail> = {}): AssignmentDetail {
  return {
    id: 1, parentId: null, level: 0, code: '26001', name: 'Parent', year: 2026, state: AssignmentState.Ongoing,
    dateStarted: '2026-02-01T00:00:00', dateOfExpectedCompletion: '2026-06-30T00:00:00',
    percentFinished: 10, category: null, description: '', sections: [{ id: 4, name: 'Payroll', departmentId: 1, totalAss: 0, totalCompleted: 0, totalLate: 0 }], owner: null,
    position: null, solverList: [person], createdBy: person, coworkers: [], informed: [], dateClosed: null, dateCreated: '2026-01-15T00:00:00', departments: [], primaryDepartmentId: 1, tags: [],
    isLocked: false, lockedAtUtc: null, lockedBy: null, rowVersion: 'AA==', canReadAttachments: true,
    depth: 1, hasChildren: false, isReviewSubmitter: false, canSubmitForReview: false, canApproveReview: false, canCreateSubAssignment: false,
    isTransfered: false, canceledByAncestor: null, openDescendantCount: 0, isShared: false, ...over,
  };
}

describe('assignment form model', () => {
  it('reports every missing field at once, in reading order', () => {
    // 2025 is past, so no default deadline.
    const errors = validate(newValues(2025), { topLevelCreate: true });
    expect(Object.keys(errors)).toEqual(['name', 'solvers', 'sections', 'dateDue']);
    expect(fieldOrder.filter((f) => errors[f])).toEqual(['name', 'dateDue', 'solvers', 'sections']);
  });

  it('asks for a reserved number only when numbering is manual', () => {
    const v = { ...newValues(2026), autoNumber: false };
    expect(validate(v, { topLevelCreate: true }).reservation).toBe('Pick a reserved number.');
    expect(validate(v, { topLevelCreate: false }).reservation).toBeUndefined();
  });

  it('keeps a sub-assignment inside its parent\'s dates and sections', () => {
    const parent = detail();
    const v = { ...newValues(2026, parent), name: 'x', solvers: [person], dateStarted: '2026-03-01', dateDue: '2026-07-15' };
    expect(v.sections).toEqual([{ id: 4, name: 'Payroll', departmentId: 1 }]);
    expect(validate(v, { topLevelCreate: false, parent }).dateDue).toMatch(/parent task's/);
  });

  const at = (day: string) => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(`${day}T10:00:00`));
  };

  describe('new-task defaults', () => {
    afterEach(() => vi.useRealTimers());

    it('top level is due 31.12. of its year, empty when that is past', () => {
      at('2026-11-26');
      expect(newValues(2026).dateDue).toBe('2026-12-31');
      expect(newValues(2027).dateDue).toBe('2027-12-31');
      expect(newValues(2025).dateDue).toBe('');
    });

    it('a sub-task is due in a month', () => {
      at('2026-02-10');
      expect(newValues(2026, detail({ dateOfExpectedCompletion: '2026-12-31T00:00:00' })).dateDue).toBe('2026-03-10');
    });

    it('a sub-task is not due after its parent', () => {
      at('2026-06-10');
      expect(newValues(2026, detail()).dateDue).toBe('2026-06-30');
    });

    it('31.1. plus a month is the end of February', () => {
      at('2027-01-31');
      const parent = detail({ year: 2027, dateStarted: '2027-01-01T00:00:00', dateOfExpectedCompletion: '2027-12-31T00:00:00' });
      expect(newValues(2027, parent).dateDue).toBe('2027-02-28');
      at('2028-01-31');
      expect(newValues(2028, { ...parent, year: 2028, dateStarted: '2028-01-01T00:00:00', dateOfExpectedCompletion: '2028-12-31T00:00:00' }).dateDue).toBe('2028-02-29');
    });

    it('"Responsible" is the parent\'s Solver, else me, and empty at top level', () => {
      const me = { ...person, guid: 'me', displayName: 'Me' };
      const solver = { ...person, guid: 's', displayName: 'Solver' };
      expect(newValues(2026, detail({ solverList: [solver] }), me).responsible).toBe(solver);
      expect(newValues(2026, detail({ solverList: [] }), me).responsible).toBe(me);
      expect(newValues(2026, null, me).responsible).toBeNull();
    });
  });

  describe('a new sub-assignment', () => {
    afterEach(() => vi.useRealTimers());

    it('starts today when today is in the parent\'s range', () => {
      at('2026-03-10');
      const v = newValues(2026, detail());
      expect(v.dateDue).toBe('2026-04-10');
      expect(v.dateStarted).toBe('2026-03-10');
    });

    it('starts inside the parent when today is not', () => {
      at('2026-01-05');
      expect(newValues(2026, detail()).dateStarted).toBe('2026-02-01');
      at('2026-11-02');
      expect(newValues(2026, detail()).dateStarted).toBe('2026-06-30');
    });
  });

  it('lets a shared task be numbered automatically', () => {
    const v = { ...newValues(2026), share: true, autoNumber: true };
    expect(validate(v, { topLevelCreate: true }).reservation).toBeUndefined();
  });

  it('notices a change', () => {
    const v = newValues(2026, detail());
    expect(fingerprint(v)).toBe(fingerprint(newValues(2026, detail())));
    expect(fingerprint({ ...v, name: 'Other' })).not.toBe(fingerprint(v));
  });

  // The detail page's inline editors say the same as the form.
  it('words the name and date rules once, for the form and the inline editors', () => {
    expect(nameError('  ')).toBe('Fill in the task name.');
    expect(nameError('Task')).toBeUndefined();
    const parent = detail();
    expect(scheduleError('2026-03-01', '2026-02-01')).toBe("The deadline can't be before the start.");
    expect(scheduleError('2026-03-01', '2026-07-01', parent)).toBe("The deadline can't be after the parent task's deadline (30 Jun 2026).");
    expect(scheduleError('2026-01-10', '2026-05-01', parent)).toBe("The start can't be before the parent task's start (1 Feb 2026).");
    expect(scheduleError('2026-03-01', '2026-05-01', parent)).toBeUndefined();
  });
});
