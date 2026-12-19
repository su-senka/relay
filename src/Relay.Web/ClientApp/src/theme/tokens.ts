


export const green = {
  50: '#F1FCF2',
  100: '#DEFAE1',
  200: '#BFF3C4',
  300: '#8DE897',
  400: '#54D463',
  500: '#2DBA3E',
  600: '#20992F',
  700: '#1C7928',
  800: '#1B6024',
  900: '#184F20',
  950: '#082B0E',
} as const;


export const gray = {
  50: '#F7F8F7',
  100: '#EEF0EE',
  200: '#DDE1DD',
  300: '#C2C7C2',
  400: '#9AA39A',
  500: '#6B746B',
  600: '#515951',
  700: '#3E443E',
  800: '#2A2F2A',
  900: '#1C1F1C',
  950: '#101210',
} as const;


export const semantic = {
  light: {
    error: '#D32F2F',
    warning: '#ED6C02',
    info: '#0288D1',
    success: green[500],
  },
  dark: {
    error: '#F44336',
    warning: '#FFA726',
    info: '#29B6F6',
    success: green[400],
  },
} as const;
