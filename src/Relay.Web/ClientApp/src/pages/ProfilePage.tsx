import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, useLocation } from 'react-router';
import CloseIcon from '@mui/icons-material/Close';
import MoreHorizRoundedIcon from '@mui/icons-material/MoreHorizRounded';
import { Box, Button, ButtonBase, Divider, IconButton, Stack, Tooltip, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useUser } from '../auth/useUser';
import { assignmentsApi } from '../api/clients/assignments';
import { peopleApi } from '../api/clients/lookups';
import { mentionPreferencesApi } from '../api/clients/mentionSettings';
import { profileApi } from '../api/clients/profile';
import { DeputyDialog } from '../components/DeputyDialog';
import { EmptyState } from '../components/EmptyState';
import { NotificationDashboard } from '../components/NotificationDashboard';
import { QueryStateGate } from '../components/QueryStateGate';
import { SegmentedControl } from '../components/SegmentedControl';
import { SettingsGroup, SwitchRow } from '../components/SettingsGroup';
import { Surface } from '../components/Surface';
import { UserAvatar } from '../components/UserAvatar';
import { useColorMode, type ColorPreference } from '../context/colorMode';
import { useToast } from '../context/toast';
import { useChosenDepartment } from '../context/department';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useIsDepartmentAdmin } from '../hooks/useIsDepartmentAdmin';
import { useMyPhotoVersion } from '../hooks/useProfilePhoto';
import { usePins } from './assignments/useListPage';

/** A secondary action: the quiet pill used across the app. One contained button per page at most. */
const quiet = { bgcolor: 'action.hover', color: 'text.primary', px: 1.75, '&:hover': { bgcolor: 'action.selected' } } as const;

function findEmailClaim(claims: { type: string; value: string }[]): string | null {
  return claims.find((c) => /mail|upn/i.test(c.type))?.value ?? null;
}

function Fact({ label, children, action }: { label: string; children: ReactNode; action?: ReactNode }) {
  return (
    <Stack direction="row" spacing={2} sx={{
      alignItems: 'center'
    }}>
      <Box sx={{ minWidth: 0, flexGrow: 1 }}>
        <Typography variant="caption" component="dt" sx={{
          color: 'text.secondary'
        }}>
          {label}
        </Typography>
        <Typography variant="body2" component="dd" sx={{ m: 0, overflowWrap: 'anywhere' }}>
          {children}
        </Typography>
      </Box>
      {action}
    </Stack>
  );
}

const appearance: { value: ColorPreference; label: string }[] = [
  { value: 'system', label: 'Automatic' },
  { value: 'light', label: 'Light' },
  { value: 'dark', label: 'Dark' },
];

/**
 * Me: who I am here, who stands in for me, how the app looks, what I pinned, what I was told.
 * Counts by role live on the dashboard and on Personal view, not here.
 */
export function ProfilePage() {
  const { data: user } = useUser();
  const { data: department } = useChosenDepartment();
  const isDepartmentAdmin = useIsDepartmentAdmin();
  const { preference, setPreference } = useColorMode();
  const queryClient = useQueryClient();
  const toast = useToast();
  const location = useLocation();
  useDocumentTitle('My profile');

  const [deputyOpen, setDeputyOpen] = useState(false);
  const photoInputRef = useRef<HTMLInputElement>(null);
  const myPhotoVersion = useMyPhotoVersion();

  // "Show all" in the notifications menu links to #notifications; the feed sits low on a phone.
  useEffect(() => {
    if (location.hash === '#notifications') document.getElementById('notifications')?.scrollIntoView();
  }, [location.hash]);

  const invalidatePhoto = () => {
    queryClient.invalidateQueries({ queryKey: ['profile', 'photo-versions'] });
    queryClient.invalidateQueries({ queryKey: ['profile', 'photo'] });
  };

  const uploadPhoto = useMutation({
    mutationFn: (file: File) => profileApi.uploadPhoto(file),
    onSuccess: () => {
      invalidatePhoto();
      toast('Photo saved.');
    },
    onError: (e) => toast.error(e instanceof Error && e.message ? e.message : "Couldn't upload the photo."),
  });

  const deletePhoto = useMutation({
    mutationFn: () => profileApi.deletePhoto(),
    onSuccess: () => {
      invalidatePhoto();
      toast('Photo removed.');
    },
    onError: () => toast.error("Couldn't remove the photo."),
  });

  const pins = usePins();
  const pinned = useQuery({
    queryKey: ['assignments', 'pinned'],
    queryFn: assignmentsApi.pinned,
    enabled: !!user,
    staleTime: 2 * 60_000,
  });

  const deputy = useQuery({
    queryKey: ['people', 'deputy', user?.id],
    queryFn: () => peopleApi.getDeputy(user!.id!),
    enabled: !!user?.id,
  });

  if (!user) return null;

  const role = user.isSuperAdmin ? 'App admin' : isDepartmentAdmin.data ? 'Department admin' : 'User';
  const email = findEmailClaim(user.claims);

  return (
    <Box sx={{ maxWidth: 1240, mx: 'auto' }}>
      <Stack
        direction={{ xs: 'column', sm: 'row' }}
        spacing={{ xs: 2, sm: 2.5 }}
        sx={{
          alignItems: { xs: 'flex-start', sm: 'center' },
          mb: 3.5,
          px: 0.25
        }}>
        <UserAvatar guid={user.id} name={user.name} version={myPhotoVersion} size={72} />
        <Box sx={{ minWidth: 0, flexGrow: 1 }}>
          <Typography variant="h2" component="h1" sx={{ overflowWrap: 'anywhere' }}>
            {user.name}
          </Typography>
          <Typography variant="body1" sx={{
            color: 'text.secondary'
          }}>
            {department ? `${role} · ${department.abbreviation || department.departmentName}` : role}
          </Typography>
        </Box>
        <Stack direction="row" spacing={1} sx={{ flexShrink: 0 }}>
          <Button sx={quiet} onClick={() => photoInputRef.current?.click()} disabled={uploadPhoto.isPending}>
            {uploadPhoto.isPending ? 'Uploading…' : myPhotoVersion ? 'Change photo' : 'Upload photo'}
          </Button>
          {myPhotoVersion ? (
            <Button color="error" onClick={() => deletePhoto.mutate()} disabled={deletePhoto.isPending}>
              Remove photo
            </Button>
          ) : null}
          <input
            ref={photoInputRef}
            type="file"
            accept="image/*"
            hidden
            onChange={(e) => {
              const file = e.target.files?.[0];
              e.target.value = '';
              if (file) uploadPhoto.mutate(file);
            }}
          />
        </Stack>
      </Stack>

      <Box
        sx={{
          display: 'grid',
          gap: 2.5,
          alignItems: 'start',
          gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: 'minmax(0, 5fr) minmax(0, 7fr)' },
        }}
      >
        <Stack spacing={2.5} sx={{ minWidth: 0 }}>
          <Surface title="Details">
            <Stack component="dl" spacing={1.5} sx={{ m: 0 }}>
              {email && <Fact label="E-mail">{email}</Fact>}
              {department && (
                <Fact
                  label="Department"
                  action={
                    // Its admins and position holders, read only.
                    <Button size="small" sx={quiet} component={Link} to="/profile/department">
                      Info
                    </Button>
                  }
                >
                  {department.departmentName}
                </Fact>
              )}
              {user.id && (
                <Fact
                  label="My work"
                  action={
                    <Button size="small" sx={quiet} component={Link} to={`/people/${user.id}`}>
                      Open
                    </Button>
                  }
                >
                  Workload, progress and all my tasks
                </Fact>
              )}
              <Fact
                label="Deputy"
                action={
                  user.id && (
                    <Button size="small" sx={quiet} onClick={() => setDeputyOpen(true)}>
                      {deputy.data ? 'Change' : 'Set'}
                    </Button>
                  )
                }
              >
                {deputy.isPending ? '…' : deputy.data?.displayName ?? 'Not set'}
              </Fact>
            </Stack>
          </Surface>

          <Surface title="Appearance" subtitle="Follows your system setting automatically.">
            <SegmentedControl
              wrap
              label="Appearance"
              value={preference}
              onChange={setPreference}
              segments={appearance}
            />
          </Surface>

          <MentionNoticesSurface />

          <Surface title="Pinned tasks" flush>
            <QueryStateGate isPending={pinned.isPending} error={pinned.error}>
              {!pinned.data?.length ? (
                <Box sx={{ px: 2.5, pb: 1.5 }}>
                  <EmptyState
                    compact
                    message={
                      // The icon is the detail's "More actions" button; the words say it without it.
                      <>
                        Pin a task on its detail page: in the More actions{' '}
                        <MoreHorizRoundedIcon aria-hidden fontSize="inherit" sx={{ verticalAlign: '-0.125em' }} /> menu, choose
                        Pin.
                      </>
                    }
                  />
                </Box>
              ) : (
                <Box component="ul" sx={{ listStyle: 'none', m: 0, p: 0, pb: 1 }}>
                  {pinned.data.map((a, i) => (
                    <Box component="li" key={a.id}>
                      {i > 0 && <Divider sx={{ ml: 2.5 }} />}
                      <Stack direction="row" sx={{
                        alignItems: 'center'
                      }}>
                        <ButtonBase
                          component={Link}
                          to={`/assignments/${a.id}`}
                          sx={{
                            flexGrow: 1,
                            minWidth: 0,
                            justifyContent: 'flex-start',
                            textAlign: 'left',
                            px: 2.5,
                            py: 1.25,
                            borderRadius: 0,
                            '&:hover': { bgcolor: 'action.hover' },
                          }}
                        >
                          <Typography variant="body2" sx={{ overflowWrap: 'break-word', minWidth: 0 }}>
                            {a.name}
                          </Typography>
                        </ButtonBase>
                        <Tooltip title="Unpin">
                          <IconButton size="small" aria-label={`Unpin ${a.name}`} onClick={() => pins.toggle(a.id)} sx={{ mr: 1.5 }}>
                            <CloseIcon fontSize="small" />
                          </IconButton>
                        </Tooltip>
                      </Stack>
                    </Box>
                  ))}
                </Box>
              )}
            </QueryStateGate>
          </Surface>
        </Stack>

        <Box id="notifications" sx={{ minWidth: 0, scrollMarginTop: 80 }}>
          <NotificationDashboard />
        </Box>
      </Box>

      {user.id && <DeputyDialog userGuid={user.id} open={deputyOpen} onClose={() => setDeputyOpen(false)} />}
    </Box>
  );
}

/**
 * "Mention notifications": the person's own switch, shown only while the
 * super-admin keeps mentions on for the whole app.
 */
function MentionNoticesSurface() {
  const queryClient = useQueryClient();
  const toast = useToast();
  const prefs = useQuery({ queryKey: ['profile', 'notifications'], queryFn: mentionPreferencesApi.get });
  const set = useMutation({
    mutationFn: mentionPreferencesApi.set,
    onSuccess: (data) => queryClient.setQueryData(['profile', 'notifications'], data),
    onError: () => toast.error("Couldn't save the setting."),
  });

  if (!prefs.data?.available) return null;
  return (
    <Surface title="Notifications">
      <SettingsGroup>
        <SwitchRow
          label="Mention notifications"
          description="When someone mentions you in a comment or a task description."
          checked={set.isPending && set.variables !== undefined ? set.variables : prefs.data.mentionNotices}
          disabled={set.isPending}
          onChange={(on) => set.mutate(on)}
        />
      </SettingsGroup>
    </Surface>
  );
}
