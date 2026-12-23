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
