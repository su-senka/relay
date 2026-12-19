import DownloadRoundedIcon from '@mui/icons-material/DownloadRounded';
import MenuBookRoundedIcon from '@mui/icons-material/MenuBookRounded';
import { Box, Button } from '@mui/material';
import { Link } from 'react-router';
import { manualPdfUrl } from '../api/clients/manual';
import { PageHeader } from '../components/PageHeader';
import { QueryStateGate } from '../components/QueryStateGate';
import { Unavailable } from '../components/Unavailable';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useManualInfo } from '../hooks/useManualInfo';
import { useViewportFill } from '../hooks/useViewportFill';
import { formatDate } from '../lib/format';

/**
 * Manual: the user manual a super-admin uploaded in Admin, shown in the browser's own PDF viewer,
 * filling the window. The side navigation links here only while there is one.
 */
export function ManualPage() {
  useDocumentTitle('Manual');
  const info = useManualInfo();
  const uploaded = info.data?.exists ? info.data.uploadedUtc : null;
  // The frame loads a real same-origin URL, not a blob: a blob document inherits the app's CSP, whose
  // object-src 'none' stops Chrome's PDF viewer. The upload time in the query keeps a replaced one fresh.
  const src = uploaded ? `${manualPdfUrl}?v=${encodeURIComponent(uploaded)}` : null;
  const { ref, room } = useViewportFill<HTMLDivElement>(true, { minRem: 24 });

  return (
    <QueryStateGate isPending={info.isPending} error={info.error}>
      {!src ? (
        <Unavailable
          icon={MenuBookRoundedIcon}
          title="No manual yet"
          message="An app admin hasn't uploaded it yet."
          action={
            <Button component={Link} to="/" variant="contained">
              Go to the home page
            </Button>
          }
        />
      ) : (
        <Box sx={{ maxWidth: 1240, mx: 'auto' }}>
          <PageHeader
            title="Manual"
            subtitle={uploaded ? `Updated ${formatDate(uploaded)}` : undefined}
            actions={
              <Button variant="outlined" size="small" startIcon={<DownloadRoundedIcon />} href={src} download="Manual.pdf">
                Download PDF
              </Button>
            }
          />
          <Box
            ref={ref}
            sx={{
              height: room ?? '75vh',
              minHeight: '24rem',
              border: 1,
              borderColor: 'divider',
              borderRadius: (t) => `${t.app.radius.card}px`,
              overflow: 'hidden',
              bgcolor: 'background.paper',
              display: 'flex',
            }}
          >
            <iframe title="Manual" src={src} style={{ border: 'none', flex: 1, width: '100%' }} />
          </Box>
        </Box>
      )}
    </QueryStateGate>
  );
}
