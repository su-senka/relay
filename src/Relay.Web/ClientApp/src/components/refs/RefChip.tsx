import { useState, type MouseEvent, type ReactNode } from 'react';
import { Link as RouterLink, useNavigate } from 'react-router';
import { alpha, Box, Button, Popover, Stack, Tooltip, Typography, useMediaQuery } from '@mui/material';
import type { SxProps, Theme } from '@mui/material/styles';
import { AssignmentState, type AssignmentRef } from '../../api/contracts';
import { useUser } from '../../auth/useUser';
import { deadlineText, markTone } from '../../lib/deadline';
import { assignmentStateLabel, formatAssignmentCode, shortAssignmentCode } from '../../lib/format';
import type { RefKind } from '../../lib/richText';
import { PersonHover } from '../PersonHover';
import { StatusDot } from '../StatusDot';
import { useRefs, useRefsContext } from './useRefs';

/**
 * A reference in rich text. `#` an assignment, drawn from live data
 * (its number follows a transfer); `@` a person, named by the text the server wrote on save.
 */
export function RefChip({ kind, id, fallback, inEditor = false }: { kind: RefKind; id: string; fallback: string; inEditor?: boolean }) {
  return kind === 'assignment' ? (
    <AssignmentChip id={Number(id)} fallback={fallback} inEditor={inEditor} />
  ) : (
    <PersonChip guid={id} fallback={fallback} inEditor={inEditor} />
  );
}

const chipSx = (theme: Theme, tint: 'quiet' | 'self' = 'quiet') => ({
  display: 'inline-flex',
  alignItems: 'baseline',
  gap: '0.35em',
  maxWidth: '100%',
  px: '0.4em',
  borderRadius: `${theme.app.radius.pill}px`,
  bgcolor: tint === 'self' ? 'action.selected' : alpha(theme.palette.text.primary, 0.06),
  font: 'inherit',
  lineHeight: 'inherit',
  color: 'text.primary',
  verticalAlign: 'baseline',
  whiteSpace: 'nowrap',
  textDecoration: 'none',
  '&:focus-visible': { outline: `2px solid ${theme.app.data.focus}`, outlineOffset: 2 },
  '@media print': { bgcolor: 'transparent', px: 0 },
});

function AssignmentChip({ id, fallback, inEditor }: { id: number; fallback: string; inEditor: boolean }) {
  const shared = useRefsContext();
  // In the editor there is no RichHtml around: the chip asks for itself.
  const own = useRefs(shared ? [] : [id]);
  const ref = (shared ? shared.refs : own)?.get(id);
  const navigate = useNavigate();

  if (!ref)
    return (
      <Box component="span" sx={(t) => ({ ...chipSx(t), color: 'text.secondary' })}>
        {fallback}
      </Box>
    );

  if (!ref.visible)
    return (
      <Box component="span" sx={(t) => ({ ...chipSx(t), color: 'text.secondary' })}>
        #? · no access
      </Box>
    );

  const state = ref.state ?? AssignmentState.Ongoing;
  const done = state === AssignmentState.Completed || state === AssignmentState.Canceled || !!ref.canceledByAncestor;
  const tone = markTone(state, deadlineText(ref.dateOfExpectedCompletion, state));
  const href = `/assignments/${id}`;

  const body = (
    <>
      <Box component="span" sx={{ alignSelf: 'center', display: 'inline-flex', '@media print': { display: 'none' } }}>
        <StatusDot tone={tone} />
      </Box>
      <Box component="span" sx={{ fontVariantNumeric: 'tabular-nums' }}>#{shortAssignmentCode(ref.code ?? '')}</Box>
      <Box component="span" aria-hidden>·</Box>
      <Box component="span" sx={{ maxWidth: '24ch', overflow: 'hidden', textOverflow: 'ellipsis', '@media print': { maxWidth: 'none' } }}>
        {ref.name}
      </Box>
    </>
  );

  if (inEditor)
    return (
      <Box component="span" sx={(t) => ({ ...chipSx(t), color: done ? 'text.secondary' : 'text.primary' })}>
        {body}
      </Box>
    );

  const open = (e: MouseEvent) => {
    if (e.metaKey || e.ctrlKey) return; // the browser opens the href in a new tab
    e.preventDefault();
    e.stopPropagation();
    navigate(href);
  };

  return (
    <RefPreview refData={ref} href={href}>
      {(touch) => (
        <Box
          component="a"
          href={href}
          onClick={touch ? (e: MouseEvent) => e.preventDefault() : open}
          sx={(t) => ({ ...chipSx(t), color: done ? 'text.secondary' : 'text.primary', cursor: 'pointer', '&:hover': { bgcolor: 'action.hover' } })}
        >
          {body}
        </Box>
      )}
    </RefPreview>
  );
}

/** Hover with a mouse, tap on touch: the whole code, the parent, state, deadline, Solver, and Open. */
function RefPreview({ refData: r, href, children }: { refData: AssignmentRef; href: string; children: (touch: boolean) => ReactNode }) {
  const touch = useMediaQuery('(hover: none)');
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);
  const state = r.state ?? AssignmentState.Ongoing;
  const deadline = deadlineText(r.dateOfExpectedCompletion, state);

  const card = (
    <Stack spacing={0.5} onClick={(e) => e.stopPropagation()} sx={{ maxWidth: '20rem' }}>
      <Typography
        variant="caption"
        sx={{
          color: 'text.secondary',
          fontVariantNumeric: 'tabular-nums'
        }}>
        {formatAssignmentCode(r.code)}
      </Typography>
      <Typography variant="body2" sx={{ fontWeight: 600, display: '-webkit-box', WebkitLineClamp: 3, WebkitBoxOrient: 'vertical', overflow: 'hidden' }}>
        {r.name}
      </Typography>
      {r.parent && (
        <Typography variant="caption" sx={{
          color: 'text.secondary'
        }}>
          in {formatAssignmentCode(r.parent.code)} – {r.parent.name}
        </Typography>
      )}
      <Stack direction="row" spacing={0.75} sx={{
        alignItems: 'center'
      }}>
        <StatusDot tone={markTone(state, deadline)} />
        <Typography variant="caption">
          {assignmentStateLabel({ state, canceledByAncestor: r.canceledByAncestor })} · due {deadline.text}
        </Typography>
      </Stack>
      {!!r.solvers?.length && <Typography variant="caption">Solver: {r.solvers.join(', ')}</Typography>}
      <Box>
        <Button size="small" variant="outlined" component={RouterLink} to={href} onClick={() => setAnchor(null)} sx={{ mt: 0.5 }}>
          Open
        </Button>
      </Box>
    </Stack>
  );

  if (touch)
    return (
      <>
        <Box component="span" onClickCapture={(e: MouseEvent<HTMLElement>) => setAnchor(e.currentTarget)}>
          {children(true)}
        </Box>
        {anchor && (
          <Popover
            open
            anchorEl={anchor}
            onClose={() => setAnchor(null)}
            onClick={(e) => e.stopPropagation()}
            anchorOrigin={{ vertical: 'bottom', horizontal: 'left' }}
            slotProps={{ paper: { sx: { px: 1.5, py: 1 } } }}
          >
            {card}
          </Popover>
        )}
      </>
    );

  return (
    <Tooltip title={card} enterDelay={300} placement="top-start" describeChild>
      <span>{children(false)}</span>
    </Tooltip>
  );
}

function PersonChip({ guid, fallback, inEditor }: { guid: string; fallback: string; inEditor: boolean }) {
  const { data: user } = useUser();
  const self = !!user?.id && user.id.toLowerCase() === guid.toLowerCase();
  const sx: SxProps<Theme> = (t) => chipSx(t, self ? 'self' : 'quiet');
  const chip = (
    <Box component="span" sx={sx}>
      {fallback}
    </Box>
  );
  if (inEditor) return chip;
  return (
    <PersonHover guid={guid} displayName={fallback.replace(/^@/, '')}>
      {chip}
    </PersonHover>
  );
}
