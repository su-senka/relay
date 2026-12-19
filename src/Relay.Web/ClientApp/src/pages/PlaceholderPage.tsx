import ConstructionIcon from '@mui/icons-material/Construction';
import { Stack, Typography } from '@mui/material';
import { PageHeader } from '../components/PageHeader';


export function PlaceholderPage({ title }: { title: string }) {
  return (
    <>
      <PageHeader title={title} />
      <Stack alignItems="center" spacing={1} sx={{ py: 8, color: 'text.secondary' }}>
        <ConstructionIcon fontSize="large" />
        <Typography>Tato stránka se připravuje. Zatím ji najdete v původní aplikaci.</Typography>
      </Stack>
    </>
  );
}
