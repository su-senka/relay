import { Box, Stack, Typography } from '@mui/material';


export function HBar({
  label,
  value,
  max,
  color,
  trailing,
  onClick,
}: {
  label: React.ReactNode;
  value: number;
  max: number;
  
  color: string;
  trailing: React.ReactNode;
  onClick?: () => void;
}) {
  const pct = max > 0 ? Math.max(0, Math.min(100, (value / max) * 100)) : 0;
  return (
    <Stack
      direction="row"
      alignItems="center"
      spacing={1.5}
      onClick={onClick}
      sx={{
        cursor: onClick ? 'pointer' : 'default',
        '&:hover .hbar-fill': onClick ? { filter: 'brightness(1.08)' } : undefined,
      }}
    >
      <Typography variant="body2" sx={{ minWidth: 110, flexShrink: 0 }} noWrap>
        {label}
      </Typography>
      <Box
        sx={{
          flexGrow: 1,
          height: 10,
          borderRadius: 5,
          bgcolor: 'action.hover',
          overflow: 'hidden',
        }}
      >
        <Box
          className="hbar-fill"
          sx={{
            height: '100%',
            width: `${pct}%`,
            
            minWidth: value > 0 ? 6 : 0,
            bgcolor: color,
            borderRadius: 5,
            transition: 'width .4s ease',
          }}
        />
      </Box>
      <Typography
        variant="body2"
        sx={{ minWidth: 48, textAlign: 'right', fontVariantNumeric: 'tabular-nums', flexShrink: 0 }}
      >
        {trailing}
      </Typography>
    </Stack>
  );
}
