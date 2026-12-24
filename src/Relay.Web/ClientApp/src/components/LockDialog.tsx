import VisibilityOffRoundedIcon from '@mui/icons-material/VisibilityOffRounded';
import VisibilityRoundedIcon from '@mui/icons-material/VisibilityRounded';
import AccountTreeRoundedIcon from '@mui/icons-material/AccountTreeRounded';
import {
  Alert,
  Box,
  Button,
  CircularProgress,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Skeleton,
  Stack,
  Typography,
} from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { useId, type ReactNode } from 'react';
import { assignmentsApi } from '../api/clients/assignments';

function ImpactRow({
  icon,
  label,
  detail,
  value,
  emphasis,
}: {
  icon: ReactNode;
  label: string;
  detail: string;
  value: number;
  emphasis?: boolean;
}) {
  return (
    <Stack
      direction="row"
      spacing={1.75}
      sx={{
        alignItems: 'center',
        py: 1.5,
        '&:not(:last-of-type)': { borderBottom: 1, borderColor: 'divider' }
      }}>
      <Box sx={{ color: 'text.secondary', display: 'flex' }}>{icon}</Box>
      <Box sx={{ flexGrow: 1, minWidth: 0 }}>
        <Typography variant="body2" sx={{ fontWeight: 600 }}>
          {label}
        </Typography>
        <Typography variant="caption" sx={{
          color: 'text.secondary'
        }}>
          {detail}
        </Typography>
      </Box>
      <Typography
        variant="h4"
        component="div"
        sx={{
          fontVariantNumeric: 'tabular-nums',
          color: (t) => (emphasis && value > 0 ? t.app.data.danger : 'text.primary'),
        }}
      >
        {value}
      </Typography>
    </Stack>
  );
}

/**
 * The disclosure in front of a lock. The impact query takes the same permission as
 * locking itself, so it only runs once the dialog is actually open.
 */
export function LockDialog({
  assignmentId,
  isLocked,
  open,
  pending,
  onConfirm,
  onClose,
}: {
  assignmentId: number;
  isLocked: boolean;
  open: boolean;
  pending: boolean;
  onConfirm: () => void;
  onClose: () => void;
}) {
  const impact = useQuery({
    queryKey: ['assignments', 'lock-impact', assignmentId],
    queryFn: () => assignmentsApi.lockImpact(assignmentId),
    enabled: open,
    staleTime: 0,
    gcTime: 0,
  });

  const locking = !isLocked;
  const titleId = useId();

  return (
    <Dialog
      open={open}
      onClose={() => {
        if (!pending) onClose();
      }}
      maxWidth="xs"
      fullWidth
      aria-labelledby={titleId}
    >
      <DialogTitle id={titleId}>{locking ? 'Lock task' : 'Unlock task'}</DialogTitle>

      <DialogContent>
        <Typography
          variant="body2"
          sx={{
            color: 'text.secondary',
            mb: 2
          }}>
          {locking
            ? 'A lock hides this task and all its sub-tasks from everyone not involved in them. The people involved, their deputies, department admins and app admins keep access.'
            : 'Unlocking returns the task and its sub-tasks to the whole department\'s normal view. Pins and notification subscriptions the lock removed don\'t come back.'}
        </Typography>

        {/* Three rows when locking, two when unlocking: the placeholder is the final height. */}
        {impact.isPending && (
          <Skeleton
            variant="rounded"
            height={locking ? 3 * 62 : 2 * 62}
            sx={{ borderRadius: (t) => `${t.app.radius.control}px` }}
          />
        )}

        {impact.error && (
          <Alert severity="error" sx={{ mb: 1 }}>
            Couldn't load what the lock would change.
          </Alert>
        )}

        {impact.data && (
          <>
            <Box sx={{ borderTop: 1, borderColor: 'divider' }}>
              {locking && (
                <ImpactRow
                  icon={<VisibilityOffRoundedIcon fontSize="small" />}
                  label="Lose access"
                  detail="People who see the task now and won't once it's locked"
                  value={impact.data.viewersLosingVisibility}
                  emphasis
                />
              )}
              <ImpactRow
                icon={<VisibilityRoundedIcon fontSize="small" />}
                label="Keep access"
                detail="The people involved, their deputies and department admins"
                value={impact.data.viewersRetainingVisibility}
              />
              <ImpactRow
                icon={<AccountTreeRoundedIcon fontSize="small" />}
                label="Scope"
                detail="This task and its sub-tasks"
                value={impact.data.assignmentsInSubtree}
              />
            </Box>

            {locking && impact.data.viewersLosingVisibility > 0 && (
              <Alert severity="warning" sx={{ mt: 2 }}>
                Locking also removes the pins and notification subscriptions these people have on the task.
              </Alert>
            )}
          </>
        )}
      </DialogContent>

      <DialogActions>
        <Button onClick={onClose} disabled={pending}>
          Cancel
        </Button>
        <Button
          variant="contained"
          color={locking ? 'primary' : 'inherit'}
          onClick={onConfirm}
          disabled={pending || impact.isPending || !!impact.error}
          startIcon={pending ? <CircularProgress size={16} color="inherit" /> : undefined}
        >
          {locking ? 'Lock' : 'Unlock'}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
