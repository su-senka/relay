import FormatBoldIcon from '@mui/icons-material/FormatBold';
import FormatItalicIcon from '@mui/icons-material/FormatItalic';
import FormatListBulletedIcon from '@mui/icons-material/FormatListBulleted';
import FormatListNumberedIcon from '@mui/icons-material/FormatListNumbered';
import { Box, Divider, IconButton, Stack, Tooltip, Typography } from '@mui/material';
import { EditorContent, useEditor } from '@tiptap/react';
import StarterKit from '@tiptap/starter-kit';

interface Props {
  value: string;
  onChange: (html: string) => void;
  label?: string;
  minRows?: number;
  disabled?: boolean;
}

export function RichTextEditor({ value, onChange, label, minRows = 3, disabled = false }: Props) {
  const editor = useEditor({
    extensions: [StarterKit],
    content: value,
    editable: !disabled,
    onUpdate: ({ editor: e }) => onChange(e.getHTML()),
  });

  const btn = (title: string, active: boolean, onClick: () => void, icon: React.ReactNode) => (
    <Tooltip title={title} key={title}>
      <span>
        <IconButton
          size="small"
          disabled={disabled}
          onClick={onClick}
          color={active ? 'primary' : 'default'}
          sx={{ borderRadius: 1 }}
        >
          {icon}
        </IconButton>
      </span>
    </Tooltip>
  );

  return (
    <Box>
      {label && (
        <Typography
          component="label"
          variant="body2"
          sx={{ display: 'block', mb: 0.5, fontSize: '0.75rem', color: 'text.secondary' }}
        >
          {label}
        </Typography>
      )}
      <Box
        sx={{
          border: '1px solid',
          borderColor: 'rgba(0,0,0,0.23)',
          borderRadius: 1,
          '&:hover': { borderColor: 'rgba(0,0,0,0.87)' },
          '&:focus-within': {
            borderColor: 'primary.main',
            boxShadow: (theme) => `0 0 0 1px ${theme.palette.primary.main}`,
          },
          '& .ProseMirror': {
            minHeight: `${minRows * 1.6}em`,
            outline: 'none',
            padding: '8px 14px',
            fontSize: '0.875rem',
            '& p': { margin: '0 0 0.4em' },
            '& p:last-child': { marginBottom: 0 },
            '& ul, & ol': { paddingLeft: '1.5em', margin: '0 0 0.4em' },
            '& li p': { margin: 0 },
          },
        }}
      >
        <Stack
          direction="row"
          spacing={0.25}
          alignItems="center"
          sx={{ px: 0.5, py: 0.25, borderBottom: '1px solid', borderColor: 'divider' }}
        >
          {btn('Tučné (Ctrl+B)', editor?.isActive('bold') ?? false, () => editor?.chain().focus().toggleBold().run(), <FormatBoldIcon fontSize="small" />)}
          {btn('Kurzíva (Ctrl+I)', editor?.isActive('italic') ?? false, () => editor?.chain().focus().toggleItalic().run(), <FormatItalicIcon fontSize="small" />)}
          <Divider orientation="vertical" flexItem sx={{ mx: 0.25 }} />
          {btn('Odrážkový seznam', editor?.isActive('bulletList') ?? false, () => editor?.chain().focus().toggleBulletList().run(), <FormatListBulletedIcon fontSize="small" />)}
          {btn('Číslovaný seznam', editor?.isActive('orderedList') ?? false, () => editor?.chain().focus().toggleOrderedList().run(), <FormatListNumberedIcon fontSize="small" />)}
        </Stack>
        <EditorContent editor={editor} />
      </Box>
    </Box>
  );
}
