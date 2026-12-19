import { NodeViewWrapper, type ReactNodeViewProps } from '@tiptap/react';
import type { RefKind } from '../../lib/richText';
import { RefChip } from './RefChip';

/** A reference inside the editor: the same chip, but a click selects it rather than opening anything. */
export function RefNodeView({ node }: ReactNodeViewProps) {
  return (
    <NodeViewWrapper as="span" data-drag-handle>
      <RefChip kind={node.attrs.kind as RefKind} id={String(node.attrs.id)} fallback={String(node.attrs.label ?? '')} inEditor />
    </NodeViewWrapper>
  );
}
