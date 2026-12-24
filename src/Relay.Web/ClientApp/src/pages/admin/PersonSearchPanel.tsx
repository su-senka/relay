import { useState } from 'react';
import ChevronRightRoundedIcon from '@mui/icons-material/ChevronRightRounded';
import { Box, ButtonBase, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router';
import { peopleApi as lookups } from '../../api/clients/lookups';
import { EmptyState } from '../../components/EmptyState';
import { SearchField } from '../../components/SearchField';
import { AdminScroll, PanelShell } from './shared';

/** Find anyone in the directory by name (super-admins) and open their page. */
export function PersonSearchPanel() {
  const [value, setValue] = useState('');
  const term = value.trim();

  const found = useQuery({
    queryKey: ['people', 'search', term],
    queryFn: () => lookups.search(term, 20),
    enabled: term.length >= 2,
    staleTime: 60_000,
  });

  return (
    <PanelShell
      title="Find a person"
      subtitle="Anyone in the directory. A person's page opens only once they have signed in to the app."
      headerExtras={<SearchField label="Search people" placeholder="First or last name" value={value} onChange={setValue} />}
    >
      <Box sx={{ mx: -2.5, mb: -2.5, borderTop: 1, borderColor: 'divider' }}>
        {term.length < 2 ? (
          <Box sx={{ px: 2.5, py: 1 }}>
            <EmptyState compact message="Type at least two characters." />
          </Box>
        ) : found.isPending ? (
          <Box sx={{ px: 2.5, py: 1.5 }}>
            <Typography variant="body2" sx={{
              color: 'text.secondary'
            }}>
              Searching…
            </Typography>
          </Box>
        ) : found.error ? (
          <Box sx={{ px: 2.5, py: 1.5 }}>
            <Typography variant="body2" sx={{ color: (t) => t.app.data.danger }}>
              The search failed.
            </Typography>
          </Box>
        ) : found.data.length === 0 ? (
          <Box sx={{ px: 2.5, py: 1 }}>
            <EmptyState compact message="Nobody found." />
          </Box>
        ) : (
          <AdminScroll>
            <Box component="ul" aria-label="People found" sx={{ m: 0, p: 0, listStyle: 'none', '& > li + li': { borderTop: 1, borderColor: 'divider' } }}>
              {found.data.map((p) => (
                <li key={p.guid}>
                  <ButtonBase
                    component={Link}
                    to={`/people/${p.guid}`}
                    sx={{
                      width: '100%',
                      justifyContent: 'flex-start',
                      textAlign: 'left',
                      flexWrap: 'wrap',
                      columnGap: 2,
                      px: 2,
                      py: 1.25,
                      borderRadius: 0,
                      '&:hover': { bgcolor: 'action.hover' },
                    }}
                  >
                    <Typography variant="body2" sx={{ flex: '1 1 10rem', minWidth: 0, fontWeight: 600, overflowWrap: 'break-word' }}>
                      {p.displayName}
                    </Typography>
                    <Typography
                      variant="body2"
                      sx={{
                        color: 'text.secondary',
                        overflowWrap: 'anywhere'
                      }}>
                      {p.email}
                    </Typography>
                    <ChevronRightRoundedIcon aria-hidden fontSize="small" sx={{ color: 'text.secondary' }} />
                  </ButtonBase>
                </li>
              ))}
            </Box>
          </AdminScroll>
        )}
      </Box>
    </PanelShell>
  );
}
