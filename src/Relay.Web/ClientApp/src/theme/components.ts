import type { Components, Theme } from '@mui/material/styles';
import { gray, green } from './tokens';


export const components: Components<Theme> = {
  MuiAppBar: {
    styleOverrides: {
      root: {
        backgroundColor: green[900],
        color: '#FFFFFF',
      },
    },
  },
  
  MuiTableHead: {
    styleOverrides: {
      root: ({ theme }) => ({
        backgroundColor: theme.palette.mode === 'dark' ? gray[900] : green[50],
      }),
    },
  },
  MuiTableCell: {
    styleOverrides: {
      head: {
        fontWeight: 600,
      },
    },
  },
  
  
  MuiListItemButton: {
    styleOverrides: {
      root: {
        borderRadius: 8,
        marginLeft: 8,
        marginRight: 8,
        width: 'auto',
      },
    },
  },
  
  
  
  
  
  
  
  MuiButton: {
    styleOverrides: {
      containedPrimary: {
        backgroundColor: green[700],
        '&:hover': {
          backgroundColor: green[800],
        },
      },
    },
  },
};
