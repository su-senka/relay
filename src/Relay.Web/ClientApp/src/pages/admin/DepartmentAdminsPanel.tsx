import { useChosenDepartment } from '../../context/department';
import { PanelShell, type Notify } from './shared';
import { DepartmentAdmins } from './DepartmentAdmins';

/** Who may administer the chosen department. The same panel as a department's row in Departments. */
export function DepartmentAdminsPanel({ notify }: { notify: Notify }) {
  const { data: department } = useChosenDepartment();
  return (
    <PanelShell title="Department admins" subtitle="People with access to this department's admin pages.">
      {department && <DepartmentAdmins department={department} notify={notify} />}
    </PanelShell>
  );
}
