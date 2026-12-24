import { Children, useId, type ChangeEvent, type ReactNode } from 'react';
import { Box, Divider, Stack, Switch, Typography } from '@mui/material';

/**
 * A group of settings rows in the iOS Settings shape: rows split by a hairline, each a label (and
 * a line on what it does) with its switch at the trailing edge. `inset` gives the group its own
 * quiet fill, for a group inside an overlay; inside a card the rows sit on the card.
 */
export function SettingsGroup({ inset = false, children }: { inset?: boolean; children: ReactNode }) {
  return (
    <Stack
      divider={<Divider flexItem sx={inset ? { ml: 1.5 } : undefined} />}
      sx={
        inset
          ? {
              px: 1.5,
              borderRadius: (t) => `${t.app.radius.control}px`,
              bgcolor: 'action.hover',
            }
          : undefined
      }
    >
      {Children.toArray(children).filter(Boolean)}
    </Stack>
  );
}

/**
 * One on/off setting. The whole row toggles it (a label wraps the switch); the label names the
 * switch for screen readers and the description is read after it. `children` is what the setting
 * reveals or governs (a field), shown under the row and inside it, so no hairline cuts the two apart.
 */
export function SwitchRow({
  label,
  description,
  icon,
  checked,
  onChange,
  disabled = false,
  size = 'medium',
  children,
}: {
  label: ReactNode;
  description?: ReactNode;
  icon?: ReactNode;
  checked: boolean;
  onChange: (checked: boolean, event: ChangeEvent<HTMLInputElement>) => void;
  disabled?: boolean;
  /** `small` for a compact overlay; `medium` in a form. */
  size?: 'small' | 'medium';
  children?: ReactNode;
}) {
  const id = useId();
  const labelId = `${id}-label`;
  const descriptionId = `${id}-description`;

  return (
    <Box sx={{ py: size === 'small' ? 1.25 : 1.5 }}>
      <Box
        component="label"
        sx={{
          display: 'flex',
          alignItems: description ? 'flex-start' : 'center',
          gap: 1.5,
          cursor: disabled ? 'default' : 'pointer',
        }}
      >
        {icon && (
          <Box
            aria-hidden
            // Below `sm` the text needs the width more than the row needs its symbol.
            sx={{
              display: { xs: 'none', sm: 'flex' },
              color: 'text.secondary',
              mt: description ? 0.125 : 0,
              '& .MuiSvgIcon-root': { fontSize: '1.25rem' },
            }}
          >
            {icon}
          </Box>
        )}
        <Box sx={{ flexGrow: 1, minWidth: 0, overflowWrap: 'anywhere' }}>
          <Typography
            id={labelId}
            variant={size === 'small' ? 'body2' : 'body1'}
            component="div"
            color={disabled ? 'text.disabled' : 'text.primary'}
          >
            {label}
          </Typography>
          {description && (
            <Typography
              id={descriptionId}
              variant="caption"
              component="div"
              sx={{
                color: 'text.secondary',
                mt: 0.25
              }}>
              {description}
            </Typography>
          )}
        </Box>
        <Switch
          size={size}
          checked={checked}
          disabled={disabled}
          onChange={(e) => onChange(e.target.checked, e)}
          sx={{ flexShrink: 0, mt: description ? 0.25 : 0 }}
          slotProps={{
            input: {
              'aria-labelledby': labelId,
              'aria-describedby': description ? descriptionId : undefined,
            },
          }}
        />
      </Box>
      {children && <Box sx={{ pt: 1.5 }}>{children}</Box>}
    </Box>
  );
}
