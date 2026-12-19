import DOMPurify from 'dompurify';

export const safeHtml = (raw: string): string => DOMPurify.sanitize(raw);
