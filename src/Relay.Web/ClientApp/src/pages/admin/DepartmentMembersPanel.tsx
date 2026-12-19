import { useChosenDepartment } from '../../context/department';
import { PanelShell, type Notify } from './shared';
import { DepartmentMembers } from './DepartmentMembers';

/** Who is in the chosen department. */
export function DepartmentMembersPanel({ notify }: { notify: Notify }) {
  const { data: department } = useChosenDepartment();
  return (
    <PanelShell title="Members" subtitle="People in this department. Someone appears here after their first sign-in.">
      {department && <DepartmentMembers department={department} notify={notify} />}
    </PanelShell>
  );
}
