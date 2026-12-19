import { useRef, useState } from 'react';
import DoneIcon from '@mui/icons-material/Done';
import NotificationsIcon from '@mui/icons-material/Notifications';
import {
  Badge,
  Box,
  Button,
  Divider,
  IconButton,
  List,
  ListItemButton,
  ListItemText,
  Paper,
  Popover,
  Tooltip,
  Typography,
} from '@mui/material';
import { useNavigate } from 'react-router';
import { useMarkNotificationRead, useNotifications } from '../hooks/useNotifications';
import { formatRelativeTime } from '../lib/format';


export function NotificationsMenu() {
  const anchorRef = useRef<HTMLButtonElement>(null);
  const [open, setOpen] = useState(false);
  const navigate = useNavigate();

  const { data } = useNotifications();
  const markReadMutation = useMarkNotificationRead();

  const items = data?.items ?? [];

  const handleRowClick = (id: number, assignmentId: number | null) => {
    setOpen(false);
    markReadMutation.mutate(id);
    if (assignmentId != null) navigate(`/assignments/${assignmentId}`);
  };

  return (
    <>
      <Tooltip title="Oznámení">
        <IconButton ref={anchorRef} color="inherit" onClick={() => setOpen(true)}>
          <Badge badgeContent={items.length} color="error">
            <NotificationsIcon />
          </Badge>
        </IconButton>
      </Tooltip>

      <Popover
        open={open}
        anchorEl={anchorRef.current}
        onClose={() => setOpen(false)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
      >
        <Paper sx={{ width: 360, maxWidth: '90vw' }}>
          <Typography variant="subtitle2" sx={{ px: 2, py: 1.5 }}>
            Oznámení
          </Typography>
          <Divider />
          {items.length === 0 ? (
            <Box sx={{ py: 4, textAlign: 'center', color: 'text.secondary' }}>
              <Typography variant="body2">Žádná oznámení</Typography>
            </Box>
          ) : (
            <List sx={{ maxHeight: 420, overflowY: 'auto', py: 0 }}>
              {items.map((item, index) => (
                <Box key={item.id}>
                  {index > 0 && <Divider component="li" />}
                  <ListItemButton
                    onClick={() => handleRowClick(item.id, item.assignmentId)}
                    sx={{ alignItems: 'flex-start', gap: 1 }}
                  >
                    <ListItemText
                      primary={item.message}
                      secondary={formatRelativeTime(item.createdAt)}
                      primaryTypographyProps={{ variant: 'body2' }}
                      secondaryTypographyProps={{ variant: 'caption' }}
                    />
                    <Tooltip title="Označit jako přečtené">
                      <IconButton
                        size="small"
                        aria-label="Označit jako přečtené"
                        onClick={(e) => {
                          e.stopPropagation();
                          markReadMutation.mutate(item.id);
                        }}
                      >
                        <DoneIcon fontSize="small" />
                      </IconButton>
                    </Tooltip>
                  </ListItemButton>
                </Box>
              ))}
            </List>
          )}
          <Divider />
          <Box sx={{ textAlign: 'center', py: 0.5 }}>
            <Button
              size="small"
              onClick={() => {
                setOpen(false);
                navigate('/profile');
              }}
            >
              Zobrazit vše
            </Button>
          </Box>
        </Paper>
      </Popover>
    </>
  );
}
