import { useEffect } from 'react';

const appName = 'Relay';


export function useDocumentTitle(title: string) {
  useEffect(() => {
    document.title = `${title} – ${appName}`;
    return () => {
      document.title = appName;
    };
  }, [title]);
}
