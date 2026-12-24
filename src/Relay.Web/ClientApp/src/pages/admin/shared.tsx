import type { ReactNode } from 'react';
import AddIcon from '@mui/icons-material/Add';
import { Box, Button, ButtonBase, Skeleton, Stack, Typography } from '@mui/material';
import { EmptyState } from '../../components/EmptyState';
import { Surface } from '../../components/Surface';
import type { ToastApi } from '../../context/toast';
import { useViewportFill } from '../../hooks/useViewportFill';

/** The shared toast: `notify(message)` for a result, `notify.error(message)` for a failure. */
export type Notify = ToastApi;

/**
 * One admin panel: a Surface whose header carries the title, one line on what the panel is
 * for, and its single add action. Extras (a filter, a year) sit on their own row under the header,
 * so a phone never has to squeeze them beside the title.
 */
export function PanelShell({
  title,
  subtitle,
  onAdd,
  addLabel = 'Add',
  headerExtras,
  children,
}: {
  title: string;
  subtitle: string;
  onAdd?: () => void;
  addLabel?: string;
  headerExtras?: ReactNode;
  children: ReactNode;
}) {
  return (
    <Surface
      title={title}
      subtitle={subtitle}
      action={
        onAdd && (
          <Button variant="contained" size="small" startIcon={<AddIcon />} onClick={onAdd} sx={{ flexShrink: 0, whiteSpace: 'nowrap' }}>
            {addLabel}
          </Button>
        )
      }
      sx={{ height: 'auto' }}
    >
      {headerExtras && <Box sx={{ mb: 2 }}>{headerExtras}</Box>}
      {children}
    </Surface>
  );
}

/**
 * The admin list: flush rows split by hairlines, bleeding to the card's edges. Pending shows
 * placeholder rows, an error says so, an empty list is one line.
 */
export function AdminList({
  label,
  isPending,
  error,
  empty,
  bleedBottom = true,
  children,
}: {
  label: string;
  isPending: boolean;
  error: unknown;
  /** The empty message, or null when there are rows. */
  empty: string | null;
  /** False when something follows the list inside the same card. */
  bleedBottom?: boolean;
  children: ReactNode;
}) {
  return (
    <Box sx={{ mx: -2.5, mb: bleedBottom ? -2.5 : 0, borderTop: 1, borderBottom: bleedBottom ? 0 : 1, borderColor: 'divider' }}>
      {isPending ? (
        <Box sx={{ px: 2.5, py: 1.5 }} aria-busy="true">
          {[0, 1, 2].map((i) => (
            <Skeleton key={i} height={32} width={`${70 - i * 15}%`} />
          ))}
        </Box>
      ) : error ? (
        <Typography variant="body2" sx={{ px: 2.5, py: 2, color: (t) => t.app.data.danger }}>
          Couldn't load the list.
        </Typography>
      ) : empty !== null ? (
        <Box sx={{ px: 2.5, py: 1 }}>
          <EmptyState compact message={empty} />
        </Box>
      ) : (
        <AdminScroll fill={bleedBottom}>
          <Box component="ul" aria-label={label} sx={{ listStyle: 'none', m: 0, p: 0, '& > li + li': { borderTop: 1, borderColor: 'divider' } }}>
            {children}
          </Box>
        </AdminScroll>
      )}
    </Box>
  );
}

/** A list that is not the last thing in its card stops at about twelve rows. */
const CAPPED = 'min(576px, 60vh)';

/**
 * A panel's list that ends where the window ends: past that it scrolls inside its card, so the
 * panel's title and search stay in view. Only for a list that is the
 * last thing in its card; without the room (a phone, 200 % text) the page scrolls as before.
 * A list with more below it (`fill={false}`) gets the twelve-row cap instead.
 */
export function AdminScroll({ fill: fillWindow = true, children }: { fill?: boolean; children: ReactNode }) {
  const fill = useViewportFill<HTMLDivElement>(fillWindow);
  const maxHeight = fillWindow ? (fill.room !== null ? `${fill.room}px` : null) : CAPPED;
  return (
    <Box
      ref={fill.ref}
      data-admin-scroll={fillWindow ? 'fill' : 'capped'}
      sx={maxHeight !== null ? { maxHeight, overflowY: 'auto', overscrollBehavior: 'contain' } : undefined}
    >
      {children}
    </Box>
  );
}

const rowPadding = { px: 2.5, py: 1.25 } as const;

/**
 * One row. With `onEdit` the whole row is the button (one target, "Edit" at the end, named for
 * screen readers); `trailing` holds a row's own small action instead (e.g. "Remove").
 */
export function AdminRow({
  primary,
  secondary,
  lead,
  leadWidth,
  onEdit,
  editLabel,
  trailing,
}: {
  primary: ReactNode;
  secondary?: ReactNode;
  /** A short fixed-width first column: a number, an abbreviation. */
  lead?: ReactNode;
  /** Wider for full assignment numbers, which then never wrap. */
  leadWidth?: string;
  onEdit?: () => void;
  /** Accessible name for the edit button, e.g. "Edit category Budgeting". */
  editLabel?: string;
  trailing?: ReactNode;
}) {
  // A wide lead (a full assignment number) goes above the name on a phone, beside it from `sm`.
  const body = (
    <Box
      component="span"
      sx={{
        display: 'flex',
        flexDirection: leadWidth ? { xs: 'column', sm: 'row' } : 'row',
        gap: leadWidth ? { xs: 0, sm: 2 } : 2,
        minWidth: 0,
        flexGrow: 1,
      }}
    >
      {lead !== undefined && (
        <Typography
          variant="body2"
          component="span"
          sx={{
            width: leadWidth ? { xs: 'auto', sm: leadWidth } : '4.5rem',
            flexShrink: 0,
            fontWeight: 600,
            fontVariantNumeric: 'tabular-nums',
            ...(leadWidth ? { whiteSpace: 'nowrap' } : { overflowWrap: 'anywhere' }),
          }}
        >
          {lead}
        </Typography>
      )}
      <Box component="span" sx={{ minWidth: 0, flexGrow: 1 }}>
        <Typography variant="body2" component="span" sx={{ display: 'block', overflowWrap: 'anywhere' }}>
          {primary}
        </Typography>
        {secondary && (
          <Typography
            variant="caption"
            component="span"
            sx={{
              color: 'text.secondary',
              display: 'block',
              overflowWrap: 'anywhere'
            }}>
            {secondary}
          </Typography>
        )}
      </Box>
    </Box>
  );

  return (
    <Box component="li">
      {onEdit ? (
        <ButtonBase
          onClick={onEdit}
          aria-label={editLabel}
          sx={{
            ...rowPadding,
            width: '100%',
            gap: 2,
            justifyContent: 'flex-start',
            textAlign: 'left',
            borderRadius: 0,
            '&:hover': { bgcolor: 'action.hover' },
            '&:hover .edit-hint': { color: 'text.primary' },
          }}
        >
          {body}
          <Typography
            className="edit-hint"
            variant="body2"
            component="span"
            aria-hidden
            sx={{
              color: 'text.secondary',
              flexShrink: 0
            }}>
            Edit
          </Typography>
        </ButtonBase>
      ) : (
        <Stack
          direction="row"
          spacing={2}
          sx={[{
            alignItems: 'center'
          }, ...(Array.isArray(rowPadding) ? rowPadding : [rowPadding])]}>
          {body}
          {trailing}
        </Stack>
      )}
    </Box>
  );
}

/** A small ink text action at the end of a row. */
export function RowAction({ children, onClick, disabled, label }: { children: ReactNode; onClick: () => void; disabled?: boolean; label?: string }) {
  return (
    <Button size="small" color="inherit" onClick={onClick} disabled={disabled} aria-label={label} sx={{ color: 'text.secondary', flexShrink: 0, mr: -1 }}>
      {children}
    </Button>
  );
}
