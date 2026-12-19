import { useRef, useState } from 'react';
import { Link } from 'react-router';
import AccountBoxIcon from '@mui/icons-material/AccountBox';
import PhotoCameraIcon from '@mui/icons-material/PhotoCamera';
import AssignmentIcon from '@mui/icons-material/Assignment';
import CloseIcon from '@mui/icons-material/Close';
import DarkModeIcon from '@mui/icons-material/DarkMode';
import EmailIcon from '@mui/icons-material/Email';
import ExpandMoreIcon from '@mui/icons-material/ExpandMore';
import LightModeIcon from '@mui/icons-material/LightMode';
import PushPinIcon from '@mui/icons-material/PushPin';
import SupervisedUserCircleIcon from '@mui/icons-material/SupervisedUserCircle';
import {
  Accordion,
  AccordionDetails,
  AccordionSummary,
  Alert,
  Box,
  Button,
  CircularProgress,
  Card,
  CardActionArea,
  CardContent,
  Chip,
  Grid,
  IconButton,
  List,
  ListItemButton,
  ListItemIcon,
  ListItemText,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  Tooltip,
  Typography,
} from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useUser } from '../auth/useUser';
import { assignmentsApi } from '../api/clients/assignments';
import { peopleApi } from '../api/clients/lookups';
import { DeputyDialog } from '../components/DeputyDialog';
import { EmptyState } from '../components/EmptyState';
import { NotificationDashboard } from '../components/NotificationDashboard';
import { QueryStateGate } from '../components/QueryStateGate';
import { useChosenDepartment } from '../context/department';
import { useColorMode } from '../context/colorMode';
import { useIsDepartmentAdmin } from '../hooks/useIsDepartmentAdmin';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useMyPhotoVersion } from '../hooks/useProfilePhoto';
import { profileApi } from '../api/clients/profile';
import { UserAvatar } from '../components/UserAvatar';
import { countsFor, participationCards } from '../lib/participation';


function findEmailClaim(claims: { type: string; value: string }[]): string | null {
  const claim = claims.find((c) => /mail|upn/i.test(c.type));
  return claim?.value ?? null;
}


export function ProfilePage() {
  const { data: user } = useUser();
  const { data: department } = useChosenDepartment();
  const isDepartmentAdmin = useIsDepartmentAdmin();
  const { mode, toggle: toggleColorMode } = useColorMode();
  const queryClient = useQueryClient();
  useDocumentTitle('Můj profil');

  const [deputyOpen, setDeputyOpen] = useState(false);

  const myPhotoVersion = useMyPhotoVersion();
  const photoInputRef = useRef<HTMLInputElement>(null);
  const [photoError, setPhotoError] = useState<string | null>(null);

  const invalidatePhoto = () => {
    queryClient.invalidateQueries({ queryKey: ['profile', 'photo-versions'] });
    queryClient.invalidateQueries({ queryKey: ['profile', 'photo'] });
  };

  const uploadPhoto = useMutation({
    mutationFn: (file: File) => profileApi.uploadPhoto(file),
    onSuccess: () => {
      setPhotoError(null);
      invalidatePhoto();
    },
    onError: (e) => setPhotoError(e instanceof Error ? e.message : 'Nahrání fotky se nezdařilo.'),
  });

  const deletePhoto = useMutation({
    mutationFn: () => profileApi.deletePhoto(),
    onSuccess: () => {
      setPhotoError(null);
      invalidatePhoto();
    },
  });

  const onPhotoPicked = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    e.target.value = ''; 
    if (file) uploadPhoto.mutate(file);
  };

  const counts = useQuery({
    queryKey: ['assignments', 'personal-counts'],
    queryFn: assignmentsApi.personalCounts,
    enabled: !!user,
  });

  const pinned = useQuery({
    queryKey: ['assignments', 'pinned'],
    queryFn: assignmentsApi.pinned,
    enabled: !!user,
  });

  const deputyQuery = useQuery({
    queryKey: ['people', 'deputy', user?.id],
    queryFn: () => peopleApi.getDeputy(user!.id!),
    enabled: !!user?.id,
  });

  const unpinMutation = useMutation({
    mutationFn: (assignmentId: number) => assignmentsApi.unpin(assignmentId, user!.id!),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['assignments', 'pinned'] }),
  });

  if (!user) return null;

  const statusLabel = user.isSuperAdmin
    ? 'Administrátor aplikace'
    : isDepartmentAdmin.data
      ? 'Správce útvaru'
      : 'Uživatel';

  const isNonProd = user.environment && user.environment !== 'Production';
  const email = findEmailClaim(user.claims);

  return (
    <>
      {}
      <Paper
        variant="outlined"
        sx={{
          p: 3,
          mb: 3,
          background: (t) =>
            t.palette.mode === 'dark'
              ? 'linear-gradient(135deg, rgba(144,202,249,0.08), transparent)'
              : 'linear-gradient(135deg, rgba(25,118,210,0.06), transparent)',
        }}
      >
        <Stack
          direction={{ xs: 'column', sm: 'row' }}
          spacing={3}
          alignItems={{ xs: 'flex-start', sm: 'center' }}
          sx={{ position: 'relative' }}
        >
          <Tooltip title={mode === 'dark' ? 'Přepnout na světlý režim' : 'Přepnout na tmavý režim'}>
            <IconButton
              onClick={toggleColorMode}
              sx={{ position: 'absolute', top: 0, right: 0 }}
            >
              {mode === 'dark' ? <LightModeIcon /> : <DarkModeIcon />}
            </IconButton>
          </Tooltip>
          <Box sx={{ position: 'relative' }}>
            <UserAvatar
              guid={user.id}
              name={user.name}
              version={myPhotoVersion}
              size={72}
              sx={{ fontSize: '1.75rem' }}
            />
            <Tooltip title={myPhotoVersion ? 'Změnit fotku' : 'Nahrát fotku'}>
              <IconButton
                size="small"
                onClick={() => photoInputRef.current?.click()}
                disabled={uploadPhoto.isPending}
                sx={{
                  position: 'absolute',
                  right: -6,
                  bottom: -6,
                  bgcolor: 'background.paper',
                  boxShadow: 1,
                  '&:hover': { bgcolor: 'background.paper' },
                }}
              >
                {uploadPhoto.isPending ? <CircularProgress size={16} /> : <PhotoCameraIcon fontSize="small" />}
              </IconButton>
            </Tooltip>
            <input
              ref={photoInputRef}
              type="file"
              accept="image/*"
              hidden
              onChange={onPhotoPicked}
            />
          </Box>
          <Stack spacing={0.5} sx={{ flexGrow: 1 }}>
            <Typography variant="h5" fontWeight={700}>
              {user.name}
            </Typography>
            <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
              <Chip label={statusLabel} size="small" color="primary" variant="outlined" />
              {isNonProd && (
                <Chip label={user.environment} size="small" color="warning" sx={{ fontWeight: 700 }} />
              )}
            </Stack>
            {myPhotoVersion ? (
              <Button
                size="small"
                color="error"
                onClick={() => deletePhoto.mutate()}
                disabled={deletePhoto.isPending}
                sx={{ alignSelf: 'flex-start' }}
              >
                Odebrat fotku
              </Button>
            ) : null}
            {photoError && (
              <Alert severity="error" sx={{ mt: 1 }}>
                {photoError}
              </Alert>
            )}
          </Stack>
        </Stack>
      </Paper>

      {}
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 8 }}>
          <Paper variant="outlined" sx={{ p: 2.5 }}>
            <Stack direction="row" alignItems="center" spacing={1} sx={{ mb: 2 }}>
              <AssignmentIcon color="action" fontSize="small" />
              <Typography variant="h6">Osobní přehled</Typography>
            </Stack>
            <QueryStateGate isPending={counts.isPending} error={counts.error}>
              <Grid container spacing={2}>
                {counts.data &&
                  participationCards.map((card) => {
                    const c = countsFor(counts.data, card.participation);
                    return (
                      <Grid key={card.title} size={{ xs: 6, md: 2.4 }}>
                        <Card variant="outlined" sx={{ height: '100%' }}>
                          <CardActionArea
                            component={Link}
                            to="/personal"
                            state={{ participation: card.participation }}
                            sx={{ height: '100%' }}
                          >
                            <CardContent>
                              <Typography variant="subtitle2" color="text.secondary" noWrap>
                                {card.title}
                              </Typography>
                              <Typography variant="h4">{c.total}</Typography>
                              {c.overdue > 0 && (
                                <Typography variant="caption" sx={{ color: 'error.main' }}>
                                  Po termínu {c.overdue}
                                </Typography>
                              )}
                            </CardContent>
                          </CardActionArea>
                        </Card>
                      </Grid>
                    );
                  })}
              </Grid>
            </QueryStateGate>
          </Paper>
        </Grid>

        {}
        <Grid size={{ xs: 12, md: 4 }}>
          <Paper variant="outlined" sx={{ p: 2.5, height: '100%' }}>
            <Stack direction="row" alignItems="center" spacing={1} sx={{ mb: 2 }}>
              <AccountBoxIcon color="action" fontSize="small" />
              <Typography variant="h6">Základní informace</Typography>
            </Stack>
            <Stack spacing={1.5}>
              {email && (
                <Stack direction="row" spacing={1} alignItems="center">
                  <EmailIcon fontSize="small" color="action" />
                  <Typography variant="body2">{email}</Typography>
                </Stack>
              )}
              {department && (
                <Stack direction="row" spacing={1} alignItems="center">
                  <AccountBoxIcon fontSize="small" color="action" />
                  <Typography variant="body2">Útvar: {department.departmentName}</Typography>
                </Stack>
              )}
              <Stack direction="row" spacing={1} alignItems="center">
                <SupervisedUserCircleIcon fontSize="small" color="action" />
                <Typography variant="body2">
                  Zástupce: {deputyQuery.data ? deputyQuery.data.displayName : 'Nenastaven'}
                </Typography>
              </Stack>
            </Stack>
          </Paper>
        </Grid>

        {}
        <Grid size={{ xs: 12, md: 6 }}>
          <Paper variant="outlined" sx={{ p: 2.5, height: '100%' }}>
            <Stack direction="row" alignItems="center" spacing={1} sx={{ mb: 2 }}>
              <PushPinIcon color="action" fontSize="small" />
              <Typography variant="h6">Připnuté úkoly</Typography>
            </Stack>
            <QueryStateGate isPending={pinned.isPending} error={pinned.error}>
              {pinned.data?.length === 0 ? (
                <EmptyState message="Nemáte žádné připnuté úkoly." />
              ) : (
                <List dense disablePadding>
                  {pinned.data?.map((a) => (
                    <ListItemButton key={a.id} component={Link} to={`/assignments/${a.id}`} sx={{ borderRadius: 1 }}>
                      <ListItemIcon sx={{ minWidth: 36 }}>
                        <AssignmentIcon fontSize="small" color="disabled" />
                      </ListItemIcon>
                      <ListItemText primary={a.name} primaryTypographyProps={{ noWrap: true }} />
                      <Tooltip title="Odepnout">
                        <IconButton
                          size="small"
                          edge="end"
                          disabled={unpinMutation.isPending}
                          onClick={(e) => {
                            e.preventDefault();
                            e.stopPropagation();
                            unpinMutation.mutate(a.id);
                          }}
                        >
                          <CloseIcon fontSize="small" />
                        </IconButton>
                      </Tooltip>
                    </ListItemButton>
                  ))}
                </List>
              )}
            </QueryStateGate>
          </Paper>
        </Grid>

        {}
        <Grid size={{ xs: 12, md: 6 }}>
          <NotificationDashboard />
        </Grid>
      </Grid>

      {}
      <Accordion sx={{ mt: 3 }}>
        <AccordionSummary expandIcon={<ExpandMoreIcon />}>
          <Typography variant="subtitle2">Podrobnosti relace</Typography>
        </AccordionSummary>
        <AccordionDetails>
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>Claim</TableCell>
                <TableCell>Hodnota</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {user.claims.map((claim, index) => (
                <TableRow key={`${claim.type}-${index}`}>
                  <TableCell sx={{ wordBreak: 'break-all' }}>{claim.type}</TableCell>
                  <TableCell sx={{ wordBreak: 'break-all' }}>{claim.value}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </AccordionDetails>
      </Accordion>

      {user.id && <DeputyDialog userGuid={user.id} open={deputyOpen} onClose={() => setDeputyOpen(false)} />}
    </>
  );
}
