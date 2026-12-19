import { Box, Chip } from '@mui/material';
import type { AssignmentDetail } from '../api/contracts';
import { departmentSectionGroups } from '../lib/format';

/** "department: sections", read-only: one line per department, `FIN:` then a small chip per section. */
export function DepartmentSections({ a }: { a: Pick<AssignmentDetail, 'departments' | 'sections' | 'primaryDepartmentId'> }) {
  return (
    <>
      {departmentSectionGroups(a).map((g) => (
        <Box key={g.key} sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 0.5, mt: 0.25 }}>
          <Box component="span">{g.label}:</Box>
          {g.sections.length === 0 && (
            <Box component="span" sx={{ color: 'text.secondary' }}>
              –
            </Box>
          )}
          {g.sections.map((c) => (
            <Chip key={c.id} size="small" label={c.name} />
          ))}
        </Box>
      ))}
    </>
  );
}
