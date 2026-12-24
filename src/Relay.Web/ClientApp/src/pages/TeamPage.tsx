import { useState } from 'react';
import ArrowBackRoundedIcon from '@mui/icons-material/ArrowBackRounded';
import SearchOffRoundedIcon from '@mui/icons-material/SearchOffRounded';
import { Box, Button, Link as MuiLink, Stack, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { Link, useNavigate, useParams } from 'react-router';
import { teamsApi } from '../api/clients/teams';
import type { TeamMember } from '../api/contracts';
import { ApiError } from '../api/http';
import { PageHeader } from '../components/PageHeader';
import { Surface } from '../components/Surface';
import { Unavailable } from '../components/Unavailable';
import { useSelectedYear } from '../context/year';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { quiet } from './admin/common';
import { AdminList, AdminRow } from './admin/shared';
import { TeamDialog, type TeamTarget } from './teams/TeamDialog';

/** "3 in progress · 1 overdue"; the overdue count turns danger above zero, as everywhere. */
function Work({ member }: { member: TeamMember }) {
  if (member.open === 0)
    return (
      <Typography
        variant="caption"
        sx={{
          color: 'text.secondary',
          flexShrink: 0
        }}>nothing in progress
              </Typography>
    );
  return (
    <Typography
      variant="caption"
      sx={{
        color: 'text.secondary',
        flexShrink: 0,
        fontVariantNumeric: 'tabular-nums',
        textAlign: 'right'
      }}>
      {member.open}in progress
            {member.overdue > 0 && (
        <>
          {' · '}
          <Box component="span" sx={{ color: (t) => t.app.data.danger }}>
            {member.overdue} overdue
          </Box>
        </>
      )}
    </Typography>
  );
}

/**
 * A team's page: who is in it and how much open work each has in the
 * team's department in the chosen year, with the team's tasks one click away. Its admins edit it here
 * too. A team the caller may not see is not found, as the API answers.
 */
export function TeamPage() {
  const id = Number(useParams().id);
  const navigate = useNavigate();
  const { year } = useSelectedYear();
  const [target, setTarget] = useState<TeamTarget | null>(null);

  const team = useQuery({
    queryKey: ['teams', id, year],
    queryFn: () => teamsApi.get(id, year),
    enabled: Number.isInteger(id) && id > 0,
  });
  useDocumentTitle(team.data?.name ?? 'Team');

  if (!(Number.isInteger(id) && id > 0) || (team.error instanceof ApiError && team.error.status === 404)) {
    return (
      <Unavailable
        icon={SearchOffRoundedIcon}
        title="Team not found"
        message="The team doesn't exist, or you can't see it: a department's teams are seen by its people and the team's members."
        action={
          <Button component={Link} to="/" variant="contained">
            Go to the home page
          </Button>
        }
      />
    );
  }

  const g = team.data;
  const department = g ? g.departmentAbbreviation || String(g.departmentCode) : '';

  return (
    <Box sx={{ maxWidth: 1240, mx: 'auto' }}>
      <Button size="small" color="inherit" startIcon={<ArrowBackRoundedIcon />} onClick={() => void navigate(-1)} sx={{ color: 'text.secondary', ml: -1, mb: 1 }}>
        Back
      </Button>
      <PageHeader
        title={g?.name ?? 'Team'}
        subtitle={g ? [`Team of ${department}`, g.description].filter(Boolean).join(' · ') : undefined}
        actions={
          g && (
            <Stack direction="row" spacing={1} useFlexGap sx={{
              flexWrap: 'wrap'
            }}>
              {g.canManage && (
                <Button sx={quiet} onClick={() => setTarget({ id: g.id, departmentId: g.departmentId })}>
                  Edit
                </Button>
              )}
              <Button variant="contained" component={Link} to={`/assignments?grp=${g.id}`}>
                Team tasks
              </Button>
            </Stack>
          )
        }
      />

      <Surface
        title={g ? `Members (${g.memberCount})` : 'Members'}
        subtitle={`Tasks in progress in ${department || '…'} in ${year} where a member is solver or coworker.`}
        sx={{ height: 'auto' }}
      >
        <AdminList
          label="Members"
          isPending={team.isPending}
          error={team.error}
          empty={g?.members.length === 0 ? 'The team has no members yet.' : null}
        >
          {g?.members.map((m) => (
            <AdminRow
              key={m.person.guid}
              primary={
                // The person page is for the person and the admins of their department.
                g.canManage ? (
                  <MuiLink component={Link} to={`/people/${m.person.guid}`} color="inherit" underline="hover">
                    {m.person.displayName}
                  </MuiLink>
                ) : (
                  m.person.displayName
                )
              }
              // On a phone the counts go under the name, so the e-mail keeps its line.
              secondary={
                <>
                  {m.person.email && (
                    <MuiLink href={`mailto:${m.person.email}`} color="inherit" underline="hover">
                      {m.person.email}
                    </MuiLink>
                  )}
                  <Box component="span" sx={{ display: { xs: 'block', sm: 'none' } }}>
                    <Work member={m} />
                  </Box>
                </>
              }
              trailing={
                <Box sx={{ display: { xs: 'none', sm: 'block' }, flexShrink: 0 }}>
                  <Work member={m} />
                </Box>
              }
            />
          ))}
        </AdminList>
      </Surface>

      <TeamDialog target={target} onClose={() => setTarget(null)} onDeleted={() => void navigate('/', { replace: true })} />
    </Box>
  );
}
