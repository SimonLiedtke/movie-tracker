/** The server accepts at most this many different tags per entry, each at most this long. */
export const MAX_TAGS = 20;
export const MAX_TAG_LENGTH = 50;

/**
 * Splits the text of a tags field ("horror, date night") into tags. Blank ones are left out; the server
 * stores tags trimmed, in lower case and without duplicates.
 */
export function parseTags(text: string): string[] {
  return text
    .split(',')
    .map((tag) => tag.trim())
    .filter((tag) => tag !== '');
}

/** The tags of the filter in a URL, in their stored form, so that they match those of the server. */
export function filterTags(values: readonly string[] = []): string[] | undefined {
  const tags = values
    .map((tag) => tag.trim().replace(/\s+/g, ' ').toLowerCase())
    .filter((tag) => tag !== '');
  return tags.length ? [...new Set(tags)].sort() : undefined;
}

/** The tags as the text of a tags field. */
export function formatTags(tags: readonly string[]): string {
  return tags.join(', ');
}

/** Why the text of a tags field is refused, or null if it is fine. Mirrors the server's rules. */
export function tagsError(text: string): string | null {
  const tags = parseTags(text);
  if (tags.some((tag) => tag.length > MAX_TAG_LENGTH)) {
    return `A tag can have at most ${MAX_TAG_LENGTH} characters.`;
  }
  const different = new Set(tags.map((tag) => tag.toLowerCase().replace(/\s+/g, ' ')));
  if (different.size > MAX_TAGS) {
    return `At most ${MAX_TAGS} different tags are allowed.`;
  }
  return null;
}

/** A tag as the server stores it. */
const normalize = (tag: string) => tag.trim().replace(/\s+/g, ' ').toLowerCase();

/**
 * The existing tags that could complete the last tag in the text of a tags field: those containing
 * what is typed, the ones starting with it first. Tags that are already in the field are left out.
 */
export function suggestTags(text: string, known: readonly string[]): string[] {
  const parts = text.split(',');
  const typed = normalize(parts.pop()!);
  const entered = new Set(parts.map(normalize));
  const matches = known.filter((tag) => !entered.has(tag) && tag !== typed && tag.includes(typed));
  return [
    ...matches.filter((tag) => tag.startsWith(typed)),
    ...matches.filter((tag) => !tag.startsWith(typed)),
  ];
}

/** The text of a tags field with its last tag replaced by the picked one, ready for the next. */
export function completeTag(text: string, tag: string): string {
  const before = text.split(',').slice(0, -1);
  return (
    formatTags([...before.map((part) => part.trim()).filter((part) => part !== ''), tag]) + ', '
  );
}
