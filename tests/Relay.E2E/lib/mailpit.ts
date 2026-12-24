import { expect } from '@playwright/test';
import { MAILPIT } from './env';

export interface Mail {
  ID: string;
  Subject: string;
  Created: string;
  To: { Address: string }[];
}

export interface MailBody extends Mail {
  HTML: string;
  Text: string;
}

async function search(query: string): Promise<Mail[]> {
  const res = await fetch(`${MAILPIT}/search?limit=200&query=${encodeURIComponent(query)}`);
  if (!res.ok) throw new Error(`mailpit search ${res.status}`);
  return ((await res.json()) as { messages: Mail[] }).messages;
}

export async function body(id: string): Promise<MailBody> {
  return (await (await fetch(`${MAILPIT}/message/${id}`)).json()) as MailBody;
}

/** The card's text without markup: what a reader sees in the client. */
export function readable(mail: MailBody): string {
  const card = mail.HTML.split('padding:24px 28px;">')[1]?.split('This is an automatic message')[0] ?? mail.HTML;
  const decoded = card.replace(/<[^>]+>/g, ' ').replace(/&(#x[0-9a-f]+|#\d+|[a-z]+);/gi, decodeEntity);
  return decoded.replace(/\s+/g, ' ').trim();
}

const NAMED_ENTITIES: Record<string, string> = { nbsp: ' ', amp: '&', lt: '<', gt: '>', quot: '"', apos: "'" };

/**
 * One entity, decoded in a single pass over the text: replacing `&amp;` first and `&lt;` after would turn
 * a literal `&amp;lt;` into `<`.
 */
function decodeEntity(entity: string, name: string): string {
  if (name[0] === '#') {
    const hex = name[1] === 'x' || name[1] === 'X';
    return String.fromCodePoint(parseInt(name.slice(hex ? 2 : 1), hex ? 16 : 10));
  }
  return NAMED_ENTITIES[name.toLowerCase()] ?? entity;
}

/**
 * Waits for mail matching a subject fragment, sent to the given address. The outbox runs every
 * ten seconds and Hangfire sends after that, so allow for a few cycles.
 */
export async function waitForMail(subjectContains: string, to: string, timeout = 60_000): Promise<MailBody> {
  let found: Mail | undefined;
  await expect
    .poll(async () => {
      const mails = await search(`subject:"${subjectContains}" to:${to}`);
      found = mails.find((m) => m.Subject.includes(subjectContains) && m.To.some((t) => t.Address === to));
      return found !== undefined;
    }, { timeout, intervals: [1000, 2000, 3000] })
    .toBe(true);
  return body(found!.ID);
}

/** Every mail whose subject contains the fragment (after giving the outbox time to run). */
export async function mailsFor(subjectContains: string): Promise<Mail[]> {
  return (await search(`subject:"${subjectContains}"`)).filter((m) => m.Subject.includes(subjectContains));
}

/** Asserts nothing matching arrives for `to` within the window (outbox + send cycle). */
export async function expectNoMail(subjectContains: string, to: string, windowMs = 25_000) {
  const deadline = Date.now() + windowMs;
  while (Date.now() < deadline) {
    const mails = await mailsFor(subjectContains);
    expect(mails.filter((m) => m.To.some((t) => t.Address === to)), `unexpected mail "${subjectContains}" to ${to}`).toHaveLength(0);
    await new Promise((r) => setTimeout(r, 2500));
  }
}
