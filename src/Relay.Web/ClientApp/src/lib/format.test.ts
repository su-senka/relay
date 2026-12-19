import { describe, expect, it } from 'vitest';
import { shortAssignmentCode, toTel, departmentSectionGroups, departmentSectionLines, departmentOptionLabel } from './format';

const finance = { id: 1, code: 4000, abbreviation: 'FIN' };
const operations = { id: 2, code: 7935, abbreviation: 'OPS' };
const unnamed = { id: 3, code: 1000, abbreviation: '' };

describe('departmentSectionLines', () => {
  it('puts the own department first, then shared ones by name; sections by name', () => {
    expect(
      departmentSectionLines({
        departments: [operations, finance],
        primaryDepartmentId: 1,
        sections: [
          { name: 'Treasury', departmentId: 1 },
          { name: 'Planning office', departmentId: 2 },
          { name: 'Accounting', departmentId: 1 },
        ],
      }),
    ).toEqual(['FIN: Accounting, Treasury', 'OPS: Planning office']);
  });

  it('says "–" for a Department without sections and falls back to the code without an abbreviation', () => {
    expect(departmentSectionLines({ departments: [finance, unnamed], primaryDepartmentId: 3, sections: [] })).toEqual(['1000: –', 'FIN: –']);
  });

  it('keeps a section whose department the task is no longer on', () => {
    expect(departmentSectionLines({ departments: [finance], primaryDepartmentId: 1, sections: [{ name: 'EO', departmentId: 9 }] })).toEqual([
      'FIN: –',
      'Other department: EO',
    ]);
  });
});

describe('departmentSectionGroups', () => {
  it('puts the own department first, then by name; sections by name', () => {
    const groups = departmentSectionGroups({
      departments: [operations, finance],
      primaryDepartmentId: 1,
      sections: [
        { id: 1, name: 'Treasury', departmentId: 1 },
        { id: 2, name: 'Planning office', departmentId: 2 },
        { id: 3, name: 'Accounting', departmentId: 1 },
      ],
    });
    expect(groups.map((g) => [g.key, g.label, g.sections.map((c) => c.name)])).toEqual([
      [1, 'FIN', ['Accounting', 'Treasury']],
      [2, 'OPS', ['Planning office']],
    ]);
  });

  it('has an empty group for a Department without sections, labelled by its code', () => {
    const groups = departmentSectionGroups({ departments: [finance, unnamed], primaryDepartmentId: 3, sections: [] });
    expect(groups).toEqual([
      { key: 3, label: '1000', sections: [] },
      { key: 1, label: 'FIN', sections: [] },
    ]);
  });

  it('adds a "Other department" group (key -1) only when there are orphans', () => {
    const orphan = { id: 5, name: 'EO', departmentId: 9 };
    expect(departmentSectionGroups({ departments: [finance], primaryDepartmentId: 1, sections: [orphan] }).at(-1)).toEqual({
      key: -1,
      label: 'Other department',
      sections: [orphan],
    });
    expect(departmentSectionGroups({ departments: [finance], primaryDepartmentId: 1, sections: [] }).some((g) => g.key === -1)).toBe(
      false,
    );
  });
});

describe('departmentOptionLabel', () => {
  it('puts the number first, then the abbreviation', () => {
    expect(departmentOptionLabel({ code: 1000, abbreviation: 'OIT', departmentName: 'Information Technology' })).toBe('1000 OIT');
  });

  it('falls back to the full name without an abbreviation', () => {
    expect(departmentOptionLabel({ code: 1000, abbreviation: '', departmentName: 'Information Technology' })).toBe(
      '1000 Information Technology',
    );
  });

  it('shows just the number when the name is the number or empty', () => {
    expect(departmentOptionLabel({ code: 1350, abbreviation: '1350', departmentName: '1350' })).toBe('1350');
    expect(departmentOptionLabel({ code: 1350, abbreviation: '', departmentName: '' })).toBe('1350');
  });
});

describe('toTel', () => {
  it.each([
    ['+420 221 000 101', '+420221000101'],
    ['221 000 101', '221000101'],
    ['  +420-602/111.222 ', '+420602111222'],
    ['(02) 2100 0101', '0221000101'],
  ])('turns %s into %s', (input, expected) => {
    expect(toTel(input)).toBe(expected);
  });
});

describe('shortAssignmentCode', () => {
  it.each([
    ['26001', '26 001'],
    ['26001004', '26 001 004'],
    ['26001004002', '26 001 … 002'],
    ['26001004002003', '26 001 … 003'],
    ['1000 26 001', '26 001'],
    ['1000 26 001 002', '26 001 002'],
    ['1000 26 001 004 002 003', '26 001 … 003'],
  ])('%s → %s', (code, short) => expect(shortAssignmentCode(code)).toBe(short));
});
