import type { ReactNode } from 'react';
import { Box } from '@mui/material';

/**
 * The form's Cancel / Save, pinned to the bottom of the window while the form is longer than the
 * screen, on the same translucent material as the app bar. Saving never needs a scroll to the end.
 * The bar spans the content area; the buttons line up with the form's right edge (`maxWidth`),
 * inside a page column of `pageWidth` centred like the form's own.
 */
export function FormActions({ children, maxWidth, pageWidth }: { children: ReactNode; maxWidth: number; pageWidth?: number }) {
  return (
    <Box
      sx={(t) => ({
        position: 'sticky',
        bottom: 0,
        zIndex: 2,
        mt: 3,
        mx: { xs: -2, sm: -3, md: -4 },
        px: { xs: 2, sm: 3, md: 4 },
        py: 1.5,
        borderTop: 1,
        borderColor: 'divider',
        bgcolor: t.app.materials.chrome,
        backdropFilter: t.app.blur,
        WebkitBackdropFilter: t.app.blur,
      })}
    >
      <Box sx={{ maxWidth: pageWidth, mx: 'auto' }}>
        <Box sx={{ maxWidth, display: 'flex', justifyContent: 'flex-end', alignItems: 'center', gap: 1 }}>{children}</Box>
      </Box>
    </Box>
  );
}
