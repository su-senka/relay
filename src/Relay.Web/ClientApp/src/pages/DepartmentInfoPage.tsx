import type { ReactNode } from 'react';
import { Box, Skeleton, Stack, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { departmentAdminsApi } from '../api/clients/admin';
import { positionsApi } from '../api/clients/lookups';
import { EmptyState } from '../components/EmptyState';
import { PageHeader } from '../components/PageHeader';
import { QueryStateGate } from '../components/QueryStateGate';
import { ScrollFeed } from '../components/ScrollFeed';
import { Surface } from '../components/Surface';
import { UserAvatar } from '../components/UserAvatar';
import { useChosenDepartment } from '../context/department';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { plural } from '../lib/plural';

/** Tall enough for about six rows; a longer list scrolls inside its card. */
const FEED_HEIGHT = 'min(26rem, 60dvh)';

/**
 * Info about the department shown on the profile: its admins and its position holders, side by side, each a
 * list that scrolls inside its card. Read only: no actions, nothing to open; managing them is Admin.
 */
export function DepartmentInfoPage() {
  const { data: department, isPending: departmentPending } = useChosenDepartment();
  useDocumentTitle(department ? `Department ${department.abbreviation || department.departmentName}` : 'Department');

  // The same reads (and cache entries) as Admin uses; both are open to any signed-in user.
  const admins = useQuery({
    queryKey: ['departments', 'detail', department?.id],
    queryFn: () => departmentAdminsApi.getDepartment(department!.id),
    select: (r) => [...r.department.admins].sort((a, b) => a.displayName.localeCompare(b.displayName, 'en')),
    enabled: department !== undefined,
  });
  const functions = useQuery({
    queryKey: ['positions', department?.id],
    queryFn: () => positionsApi.forDepartment(department!.id),
    select: (fs) => [...fs].sort((a, b) => a.abbreviation.localeCompare(b.abbreviation, 'en')),
    enabled: department !== undefined,
  });

  return (
    <Box sx={{ maxWidth: 1240, mx: 'auto' }}>
      <PageHeader
        title={department?.departmentName ?? 'Department'}
        subtitle={department ? `Department · ${department.abbreviation || department.code}` : undefined}
      />
      <QueryStateGate isPending={departmentPending} error={null}>
        {department ? (
          <Box
            sx={{
              display: 'grid',
              gap: 2.5,
              alignItems: 'start',
              gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: 'repeat(2, minmax(0, 1fr))' },
            }}
          >
            <PeopleCard
              title="Admins"
              count={admins.data?.length}
              noun={['admin', 'admins']}
              pending={admins.isPending}
              error={admins.error}
              empty="The department has no admin."
            >
              {admins.data?.map((a) => (
                <PersonRow key={a.guid} guid={a.guid} name={a.displayName} detail={a.email || undefined} />
              ))}
            </PeopleCard>
            <PeopleCard
              title="Positions"
              count={functions.data?.length}
              noun={['position', 'positions']}
              pending={functions.isPending}
              error={functions.error}
              empty="The department has no position."
            >
              {functions.data?.map((f) => (
                <PersonRow
                  key={f.id}
                  guid={f.manager?.guid}
                  name={f.manager?.displayName ?? 'Vacant'}
                  vacant={!f.manager}
                  detail={`${f.abbreviation} – ${f.positionName}`}
                />
              ))}
            </PeopleCard>
          </Box>
        ) : (
          <EmptyState message="Your account isn't in a department." />
        )}
      </QueryStateGate>
    </Box>
  );
}

function PeopleCard({
  title,
  count,
  noun,
  pending,
  error,
  empty,
  children,
}: {
  title: string;
  count: number | undefined;
  noun: readonly [one: string, other: string];
  pending: boolean;
  error: unknown;
  empty: string;
  children: ReactNode;
}) {
  return (
    <Surface title={title} subtitle={count !== undefined ? `${count} ${plural(count, noun)}` : undefined} flush>
      <QueryStateGate
        isPending={pending}
        error={error}
        fallback={
          <Stack spacing={1.5} sx={{ px: 2.5, py: 1.5 }}>
            {[0, 1, 2].map((i) => (
              <Skeleton key={i} variant="rounded" height={40} />
            ))}
          </Stack>
        }
      >
        {count ? (
          <ScrollFeed label={title} maxHeight={FEED_HEIGHT} sx={{ pb: 1 }}>
            {children}
          </ScrollFeed>
        ) : (
          <Box sx={{ px: 2.5, pb: 2.5 }}>
            <EmptyState compact message={empty} />
          </Box>
        )}
      </QueryStateGate>
    </Surface>
  );
}

/** One person: their photo or initials, the name, and under it the mail or the function. Not a link. */
function PersonRow({ guid, name, detail, vacant = false }: { guid?: string; name: string; detail?: string; vacant?: boolean }) {
  return (
    <Stack
      component="li"
      direction="row"
      spacing={1.5}
      sx={{
        alignItems: 'center',
        px: 2.5,
        py: 1,
        minWidth: 0
      }}>
      <UserAvatar guid={guid} name={vacant ? '?' : name} size={36} aria-hidden />
      <Box sx={{ minWidth: 0 }}>
        <Typography variant="body2" color={vacant ? 'text.secondary' : 'text.primary'} sx={{ overflowWrap: 'anywhere' }}>
          {name}
        </Typography>
        {detail && (
          <Typography
            variant="caption"
            component="div"
            sx={{
              color: 'text.secondary',
              overflowWrap: 'anywhere'
            }}>
            {detail}
          </Typography>
        )}
      </Box>
    </Stack>
  );
}
