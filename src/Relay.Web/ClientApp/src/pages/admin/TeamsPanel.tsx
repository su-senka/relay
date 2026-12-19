import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { teamsApi } from '../../api/clients/teams';
import { plural } from '../../lib/plural';
import { TeamDialog, type TeamTarget } from '../teams/TeamDialog';
import { AdminList, AdminRow, PanelShell } from './shared';

const members = (n: number) => `${n} ${plural(n, ['member', 'members'])}`;

/**
 * "Teams": named sets of people the department's people filter by and add
 * to a task in one step. Each has its own page too (`/teams/:id`), linked from its members' person pages.
 */
export function TeamsPanel({ departmentId }: { departmentId: number }) {
  const list = useQuery({ queryKey: ['teams', 'department', departmentId], queryFn: () => teamsApi.forDepartment(departmentId) });
  const [target, setTarget] = useState<TeamTarget | null>(null);

  return (
    <PanelShell
      title="Teams"
      subtitle="People the department often works with: filter tasks by team, or add a whole team as coworkers."
      onAdd={() => setTarget({ id: null, departmentId })}
      addLabel="New team"
    >
      <AdminList label="Teams" isPending={list.isPending} error={list.error} empty={list.data?.length === 0 ? 'The department has no teams yet.' : null}>
        {list.data?.map((g) => (
          <AdminRow
            key={g.id}
            primary={g.name}
            secondary={[members(g.memberCount), g.description].filter(Boolean).join(' · ')}
            onEdit={() => setTarget({ id: g.id, departmentId })}
            editLabel={`Edit team ${g.name}`}
          />
        ))}
      </AdminList>

      <TeamDialog target={target} onClose={() => setTarget(null)} />
    </PanelShell>
  );
}
