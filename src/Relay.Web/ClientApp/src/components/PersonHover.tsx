import { useState, type ReactNode } from 'react';
import { Box, ButtonBase, Link, Popover, Tooltip, Typography, useMediaQuery } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { peopleApi } from '../api/clients/people';

/**
 * A person's name with a contact card: name and e-mail (a mailto: link). On a hover device the
 * card is a tooltip; on touch (no hover) a tap on the name opens it as a popover. The contact is
 * fetched once the card opens, so a list of rows costs no requests until someone hovers or taps a
 * name. Kept light: it sits in memoized table rows, so the popover is only mounted while open.
 */
export function PersonHover({ guid, displayName, children }: { guid: string; displayName: string; children: ReactNode }) {
  const touch = useMediaQuery('(hover: none)');
  const [open, setOpen] = useState(false);
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);
  const { data, isPending, isError } = useQuery({
    queryKey: ['people', 'contact', guid],
    queryFn: () => peopleApi.contact(guid),
    enabled: open,
    staleTime: 10 * 60_000,
  });

  const card = (
    // The card is portalled but React events still bubble to the owner: a tap on a link must not
    // open the table row behind it.
    <Box onClick={(e) => e.stopPropagation()}>
      <Typography variant="body2" sx={{ fontWeight: 600 }}>
        {data?.displayName || displayName}
      </Typography>
      {isPending && open && <Typography variant="caption" component="div">Loading…</Typography>}
      {!isError && data?.email && (
        <Typography variant="caption" component="div">
          <Link href={`mailto:${data.email}`} color="inherit" underline="always">{data.email}</Link>
        </Typography>
      )}
    </Box>
  );

  if (touch) {
    return (
      <>
        <ButtonBase
          component="span"
          onClick={(e: React.MouseEvent<HTMLElement>) => {
            e.stopPropagation();
            setAnchor(e.currentTarget);
            setOpen(true);
          }}
          sx={{ font: 'inherit', color: 'inherit', textAlign: 'inherit', verticalAlign: 'baseline', borderRadius: 0.5 }}
        >
          {children}
        </ButtonBase>
        {open && (
          <Popover
            open
            anchorEl={anchor}
            onClose={() => setOpen(false)}
            onClick={(e) => e.stopPropagation()}
            anchorOrigin={{ vertical: 'bottom', horizontal: 'left' }}
            slotProps={{ paper: { sx: { px: 1.5, py: 1, maxWidth: '20rem' } } }}
          >
            {card}
          </Popover>
        )}
      </>
    );
  }

  return (
    <Tooltip
      title={card}
      enterDelay={400}
      placement="top-start"
      onOpen={() => setOpen(true)}
      onClose={() => setOpen(false)}
    >
      <span>{children}</span>
    </Tooltip>
  );
}
