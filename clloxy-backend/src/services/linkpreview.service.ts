import { query } from '../db/connection';
import { logger } from '../config/logger';

interface LinkPreview {
  url: string;
  title?: string;
  description?: string;
  imageUrl?: string;
  domain?: string;
}

// Extract all URLs from a text string
function extractUrls(text: string): string[] {
  const urlRegex = /https?:\/\/[^\s<>"{}|\\^`[\]]+/gi;
  const matches = text.match(urlRegex) ?? [];
  // Deduplicate and limit to first 3 URLs
  return [...new Set(matches)].slice(0, 3);
}

// Fetch OpenGraph metadata from a URL
export async function fetchOpenGraph(url: string): Promise<LinkPreview | null> {
  try {
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 5000); // 5s timeout

    const response = await fetch(url, {
      signal: controller.signal,
      headers: {
        'User-Agent': 'Clloxy/1.0 (+https://clloxy.app) LinkPreviewBot',
        Accept: 'text/html',
      },
      redirect: 'follow',
    });

    clearTimeout(timeout);

    if (!response.ok) return null;

    const contentType = response.headers.get('content-type') ?? '';
    if (!contentType.includes('text/html')) return null;

    // Read at most 50KB to extract head tags
    const reader = response.body?.getReader();
    if (!reader) return null;

    let html = '';
    let bytesRead = 0;
    while (bytesRead < 50_000) {
      const { done, value } = await reader.read();
      if (done) break;
      html += new TextDecoder().decode(value);
      bytesRead += value.length;
      // Stop once we've seen </head>
      if (html.includes('</head>')) break;
    }
    reader.cancel();

    const preview: LinkPreview = { url };

    // Extract domain
    try {
      preview.domain = new URL(url).hostname.replace(/^www\./, '');
    } catch {}

    // Parse og: and twitter: meta tags
    const metaRegex = /<meta[^>]+>/gi;
    const metas = html.match(metaRegex) ?? [];

    for (const meta of metas) {
      const property = meta.match(/(?:property|name)=["']([^"']+)["']/i)?.[1]?.toLowerCase();
      const content = meta.match(/content=["']([^"']+)["']/i)?.[1];
      if (!property || !content) continue;

      if (property === 'og:title' || property === 'twitter:title') {
        preview.title ??= content.substring(0, 200);
      } else if (property === 'og:description' || property === 'twitter:description') {
        preview.description ??= content.substring(0, 500);
      } else if (property === 'og:image' || property === 'twitter:image') {
        preview.imageUrl ??= content;
      }
    }

    // Fallback: <title> tag
    if (!preview.title) {
      const titleMatch = html.match(/<title[^>]*>([^<]+)<\/title>/i);
      if (titleMatch) preview.title = titleMatch[1].trim().substring(0, 200);
    }

    return preview.title || preview.description ? preview : null;
  } catch (err: any) {
    // Timeouts and network errors are expected — log at debug level
    logger.debug({ url, err: err.message }, '[LinkPreview] Fetch failed');
    return null;
  }
}

// Store a link preview for a message
async function storeLinkPreview(messageId: string, preview: LinkPreview): Promise<void> {
  await query(
    `INSERT INTO link_previews (message_id, url, title, description, image_url, domain)
     VALUES ($1, $2, $3, $4, $5, $6)
     ON CONFLICT (message_id, url) DO NOTHING`,
    [messageId, preview.url, preview.title ?? null, preview.description ?? null, preview.imageUrl ?? null, preview.domain ?? null],
  );
}

// Main entry point: extract URLs from message text, fetch previews, store them
// Called asynchronously after a message is saved (fire-and-forget)
export async function processMessageLinkPreviews(messageId: string, text: string): Promise<void> {
  const urls = extractUrls(text);
  if (urls.length === 0) return;

  for (const url of urls) {
    try {
      const preview = await fetchOpenGraph(url);
      if (preview) {
        await storeLinkPreview(messageId, preview);
        logger.debug({ messageId, url: preview.url }, '[LinkPreview] Stored');
      }
    } catch (err: any) {
      logger.debug({ messageId, url, err: err.message }, '[LinkPreview] Store failed');
    }
  }
}
