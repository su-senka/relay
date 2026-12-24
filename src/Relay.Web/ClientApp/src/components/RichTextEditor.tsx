import { useEffect, useId, useMemo, useRef, useState } from 'react';
import FormatBoldIcon from '@mui/icons-material/FormatBold';
import FormatColorTextIcon from '@mui/icons-material/FormatColorText';
import FormatItalicIcon from '@mui/icons-material/FormatItalic';
import FormatListBulletedIcon from '@mui/icons-material/FormatListBulleted';
import FormatListNumberedIcon from '@mui/icons-material/FormatListNumbered';
import LinkRoundedIcon from '@mui/icons-material/LinkRounded';
import { alpha, Box, Button, Divider, IconButton, ListItemIcon, Menu, MenuItem, Stack, TextField, Tooltip, Typography } from '@mui/material';
import { Extension } from '@tiptap/core';
import { EditorContent, useEditor, type Editor } from '@tiptap/react';
import { neutral } from '../theme/tokens';
import { normalizeHref, richContentSx, TEXT_COLORS, textColorHex, type TextColorName } from '../lib/richText';
import { FormDialog } from './FormDialog';
import { editorExtensions } from './editor/extensions';
import { createRefExtensions } from './editor/refNodes';
import { useUser } from '../auth/useUser';
import { useChosenDepartment } from '../context/department';
import { useMyDepartment } from '../hooks/useMyDepartment';
import { assignmentRefIds, RefsContext, useRefs } from './refs/useRefs';

interface Props {
  value: string;
  onChange: (html: string) => void;
  label?: string;
  minRows?: number;
  disabled?: boolean;
  /** Cmd/Ctrl+Enter in the editor. Enter alone stays a new line. */
  onSubmit?: () => void;
  /** The task the text belongs to: `@` offers its people first. None on "New task". */
  assignmentId?: number;
}

/**
 * Rich text with six tools (bold, italic, two lists, link, text colour). It wears the same field shape as every other input (border, hover,
 * focus ring, fill), so it reads as a field in both modes; the hard-coded black borders it had
 * vanished in dark mode. An active tool is shown by a tint, not by the accent.
 */
export function RichTextEditor({ value, onChange, label, minRows = 3, disabled = false, onSubmit, assignmentId }: Props) {
  const labelId = useId();
  // The handler lives in a ref, so the extension is created once and never calls a stale closure.
  const submitRef = useRef(onSubmit);
  // `#` and `@` read these when they search, so they stay current too.
  const { data: user } = useUser();
  const { data: department } = useChosenDepartment();
  const { data: myDepartment } = useMyDepartment();
  const current = { assignmentId, departmentId: department?.id, departmentCode: myDepartment?.code, userId: user?.id ?? undefined };
  const refContext = useRef(current);
  useEffect(() => {
    submitRef.current = onSubmit;
    refContext.current = current;
  });
  const extensions = useMemo(
    () => [
      ...editorExtensions,
      ...createRefExtensions({
        assignmentId: () => refContext.current.assignmentId,
        departmentId: () => refContext.current.departmentId,
        departmentCode: () => refContext.current.departmentCode,
        userId: () => refContext.current.userId,
      }),
      Extension.create({
        name: 'submitShortcut',
        // Not handled (false) when the editor has no onSubmit, so Mod-Enter keeps its default.
        addKeyboardShortcuts: () => ({
          'Mod-Enter': () => {
            submitRef.current?.();
            return !!submitRef.current;
          },
        }),
      }),
    ],
    [],
  );
  // All `#` chips in the text resolved in one request, not one per chip.
  const [refIds, setRefIds] = useState(() => assignmentRefIds(value));
  const refs = useRefs(refIds);
  const refsValue = useMemo(() => ({ refs }), [refs]);
  const editor = useEditor({
    extensions,
    content: value,
    editable: !disabled,
    editorProps: { attributes: { 'aria-labelledby': labelId, role: 'textbox', 'aria-multiline': 'true' } },
    onUpdate: ({ editor: e }) => {
      const html = e.getHTML();
      onChange(html);
      const ids = assignmentRefIds(html);
      setRefIds((prev) => (prev.length === ids.length && prev.every((id, i) => id === ids[i]) ? prev : ids));
    },
  });

  const [linkOpen, setLinkOpen] = useState(false);
  const [colorAnchor, setColorAnchor] = useState<HTMLElement | null>(null);
  // Back to the text once the dialog or menu is gone: focusing it while their focus trap is still
  // active loses the caret, and the next key typed went nowhere.
  const refocus = useRef(false);
  useEffect(() => {
    if (!linkOpen && !colorAnchor && refocus.current) {
      refocus.current = false;
      editor?.commands.focus();
    }
  }, [linkOpen, colorAnchor, editor]);
  const closeLink = () => {
    refocus.current = true;
    setLinkOpen(false);
  };
  const closeColor = () => {
    refocus.current = true;
    setColorAnchor(null);
  };

  const btn = (title: string, active: boolean, onClick: () => void, icon: React.ReactNode, anchor?: (el: HTMLElement) => void) => (
    <Tooltip title={title} key={title}>
      <span>
        <IconButton
          size="small"
          disabled={disabled}
          onClick={(e) => (anchor ? anchor(e.currentTarget) : onClick())}
          aria-label={title}
          aria-haspopup={anchor ? 'menu' : undefined}
          aria-pressed={active}
          sx={{ borderRadius: 1, color: active ? 'text.primary' : 'text.secondary', bgcolor: active ? 'action.selected' : undefined }}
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
          id={labelId}
          variant="caption"
          component="div"
          sx={{
            color: 'text.secondary',
            mb: 0.5
          }}>
          {label}
        </Typography>
      )}
      <Box
        sx={(t) => ({
          border: 1,
          borderColor: 'divider',
          borderRadius: `${t.app.radius.control}px`,
          bgcolor: t.palette.mode === 'dark' ? alpha(neutral[0], 0.04) : neutral[0],
          transition: `border-color .16s ${t.app.easing}, box-shadow .16s ${t.app.easing}`,
          '&:hover': { borderColor: t.palette.mode === 'dark' ? neutral[600] : neutral[300] },
          '&:focus-within': { borderColor: t.app.data.focus, boxShadow: `0 0 0 3px ${t.palette.action.focus}` },
          '& .ProseMirror': {
            minHeight: `${minRows * 1.6}em`,
            outline: 'none',
            padding: '10px 14px',
            fontSize: '0.9375rem',
            // iOS zooms into text under 16px on focus.
            '@media (pointer: coarse)': { fontSize: 16 },
            ...richContentSx(t, '0.5em'),
          },
        })}
      >
        <Stack
          direction="row"
          spacing={0.25}
          sx={{
            alignItems: 'center',
            px: 0.5,
            py: 0.25,
            borderBottom: 1,
            borderColor: 'divider'
          }}>
          {btn('Bold (Ctrl+B)', editor?.isActive('bold') ?? false, () => editor?.chain().focus().toggleBold().run(), <FormatBoldIcon fontSize="small" />)}
          {btn('Italic (Ctrl+I)', editor?.isActive('italic') ?? false, () => editor?.chain().focus().toggleItalic().run(), <FormatItalicIcon fontSize="small" />)}
          <Divider orientation="vertical" flexItem sx={{ mx: 0.25 }} />
          {btn('Bulleted list', editor?.isActive('bulletList') ?? false, () => editor?.chain().focus().toggleBulletList().run(), <FormatListBulletedIcon fontSize="small" />)}
          {btn('Numbered list', editor?.isActive('orderedList') ?? false, () => editor?.chain().focus().toggleOrderedList().run(), <FormatListNumberedIcon fontSize="small" />)}
          <Divider orientation="vertical" flexItem sx={{ mx: 0.25 }} />
          {btn('Link', editor?.isActive('link') ?? false, () => setLinkOpen(true), <LinkRoundedIcon fontSize="small" />)}
          {btn('Text color', editor?.isActive('textColor') ?? false, () => undefined, <FormatColorTextIcon fontSize="small" />, setColorAnchor)}
        </Stack>
        <RefsContext.Provider value={refsValue}>
          <EditorContent editor={editor} />
        </RefsContext.Provider>
      </Box>
      {editor && <ColorMenu editor={editor} anchor={colorAnchor} onClose={closeColor} />}
      {editor && linkOpen && <LinkDialog editor={editor} onClose={closeLink} />}
    </Box>
  );
}

/** "Text colour": Default and the five named colours, each a swatch beside its name. */
function ColorMenu({ editor, anchor, onClose }: { editor: Editor; anchor: HTMLElement | null; onClose: () => void }) {
  const current = editor.getAttributes('textColor').color as TextColorName | undefined;
  const pick = (name: TextColorName | null) => {
    const chain = editor.chain();
    (name ? chain.setMark('textColor', { color: name }) : chain.unsetMark('textColor')).run();
    onClose();
  };
  const swatch = (color: string) => (
    <Box component="span" aria-hidden sx={{ width: '0.875rem', height: '0.875rem', borderRadius: '50%', bgcolor: color }} />
  );

  return (
    // Back to the text on close (the caller), not to the toolbar button: the next key typed is text.
    <Menu anchorEl={anchor} open={anchor !== null} disableRestoreFocus onClose={onClose}>
      <MenuItem selected={!current} onClick={() => pick(null)}>
        <ListItemIcon>{swatch('text.primary')}</ListItemIcon>
        Default
      </MenuItem>
      {TEXT_COLORS.map((c) => (
        <MenuItem key={c.name} selected={current === c.name} onClick={() => pick(c.name)}>
          <ListItemIcon>
            <Box component="span" aria-hidden sx={(t) => ({ width: '0.875rem', height: '0.875rem', borderRadius: '50%', bgcolor: textColorHex(t, c.name) })} />
          </ListItemIcon>
          {c.label}
        </MenuItem>
      ))}
    </Menu>
  );
}

/**
 * "Insert link" / "Edit link": the address and the text, the text prefilled from the
 * selection (or the whole link when the caret is in one). An existing link can be removed here.
 */
function LinkDialog({ editor, onClose }: { editor: Editor; onClose: () => void }) {
  const existing = editor.getAttributes('link').href as string | undefined;
  const [initial] = useState(() => {
    if (existing) editor.chain().extendMarkRange('link').run();
    const { from, to } = editor.state.selection;
    return { text: editor.state.doc.textBetween(from, to, ' '), href: existing ?? '' };
  });
  const [href, setHref] = useState(initial.href);
  const [text, setText] = useState(initial.text);
  const [tried, setTried] = useState(false);
  const normalized = normalizeHref(href);

  const submit = () => {
    setTried(true);
    if (!normalized) return;
    const label = text.trim() || normalized.replace(/^mailto:/i, '');
    // No focus() here: the editor keeps its selection, and the caller focuses it once the dialog
    // has unmounted.
    const chain = editor.chain();
    // Same text: keep its other marks (bold, colour) and only set the link. New text: replace it.
    if (label === initial.text && initial.text) chain.setLink({ href: normalized }).run();
    else chain.insertContent({ type: 'text', text: label, marks: [{ type: 'link', attrs: { href: normalized } }] }).run();
    onClose();
  };

  const remove = () => {
    editor.chain().extendMarkRange('link').unsetLink().run();
    onClose();
  };

  return (
    <FormDialog
      open
      title={existing ? 'Edit link' : 'Insert link'}
      submitLabel={existing ? 'Save' : 'Insert'}
      maxWidth="xs"
      restoreFocus={false}
      onSubmit={submit}
      onClose={onClose}
      secondaryAction={
        existing ? (
          <Button color="inherit" onClick={remove}>
            Remove link
          </Button>
        ) : undefined
      }
    >
      <Stack spacing={2}>
        <TextField
          label="Address"
          value={href}
          onChange={(e) => setHref(e.target.value)}
          autoFocus
          fullWidth
          placeholder="https://… or email"
          error={tried && !normalized}
          helperText={tried && !normalized ? 'Enter a web address (http, https) or an email.' : undefined}
        />
        <TextField label="Text" value={text} onChange={(e) => setText(e.target.value)} fullWidth placeholder="Without text the address is shown" />
      </Stack>
    </FormDialog>
  );
}
