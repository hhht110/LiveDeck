const OWNER = "hhht110";
const REPO = "LiveDeck";
const ASSET_NAME = "LiveDeck.exe";
const TAG_RE = /^v\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$/;
const SHA256_RE = /SHA-?256[^\r\n`]*`?([0-9A-Fa-f]{64})/;
const LATEST_CACHE_SECONDS = 300;
const DOWNLOAD_CACHE_SECONDS = 86400;

const COMMON_HEADERS: Record<string, string> = {
  "X-Content-Type-Options": "nosniff",
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Methods": "GET, HEAD, OPTIONS",
};

interface GitHubAsset {
  name?: string;
  size?: number;
  browser_download_url?: string;
}

interface GitHubRelease {
  tag_name?: string;
  name?: string;
  body?: string;
  published_at?: string;
  html_url?: string;
  assets?: GitHubAsset[];
}

function jsonResponse(data: unknown, status = 200, extraHeaders?: Record<string, string>): Response {
  return new Response(JSON.stringify(data, null, 2), {
    status,
    headers: {
      "Content-Type": "application/json; charset=utf-8",
      ...COMMON_HEADERS,
      ...(extraHeaders ?? {}),
    },
  });
}

function parseSha256(body?: string): string | null {
  if (!body) return null;
  const match = SHA256_RE.exec(body);
  return match ? match[1].toUpperCase() : null;
}

async function handleLatest(request: Request, url: URL, ctx: ExecutionContext): Promise<Response> {
  const cache = caches.default;
  const cacheKey = new Request(`${url.origin}/latest.json`, { method: "GET" });
  const cached = await cache.match(cacheKey);
  if (cached) {
    console.log(JSON.stringify({ event: "latest_cache_hit", path: url.pathname }));
    if (request.method === "HEAD") {
      return new Response(null, { status: cached.status, headers: cached.headers });
    }
    return cached;
  }

  const apiUrl = `https://api.github.com/repos/${OWNER}/${REPO}/releases/latest`;
  let payload: Record<string, unknown> | null = null;
  let source = "github_api";

  try {
    const apiResp = await fetch(apiUrl, {
      headers: {
        "User-Agent": "LiveDeck-Updater/1.0",
        Accept: "application/vnd.github+json",
      },
      cf: { cacheTtl: LATEST_CACHE_SECONDS, cacheEverything: true },
    });

    if (apiResp.ok) {
      const rel = (await apiResp.json()) as GitHubRelease;
      const tag = typeof rel.tag_name === "string" ? rel.tag_name.trim() : "";
      if (TAG_RE.test(tag)) {
        const asset = Array.isArray(rel.assets)
          ? rel.assets.find((a) => a && a.name === ASSET_NAME)
          : undefined;
        const sha256 = parseSha256(rel.body);
        payload = {
          repo: `${OWNER}/${REPO}`,
          tag,
          version: tag.startsWith("v") ? tag.slice(1) : tag,
          title: rel.name ?? tag,
          notes: rel.body ?? "",
          published_at: rel.published_at ?? null,
          file: ASSET_NAME,
          size: typeof asset?.size === "number" ? asset.size : null,
          sha256,
          download_url: `${url.origin}/download/${tag}/${ASSET_NAME}`,
          github_download_url:
            asset?.browser_download_url ??
            `https://github.com/${OWNER}/${REPO}/releases/download/${tag}/${ASSET_NAME}`,
          release_url: rel.html_url ?? `https://github.com/${OWNER}/${REPO}/releases/tag/${tag}`,
          source,
        };
      }
    } else {
      console.error(JSON.stringify({ event: "github_api_non_ok", status: apiResp.status }));
    }
  } catch (err) {
    console.error(
      JSON.stringify({
        event: "github_api_error",
        error: err instanceof Error ? err.message : String(err),
      })
    );
  }

  // Fallback if GitHub API is rate-limited (403/429) or unreachable
  if (!payload) {
    source = "github_redirect";
    const redirResp = await fetch(`https://github.com/${OWNER}/${REPO}/releases/latest`, {
      method: "GET",
      redirect: "manual",
      headers: { "User-Agent": "LiveDeck-Updater/1.0" },
    });
    const loc = redirResp.headers.get("Location") ?? "";
    const marker = "/releases/tag/";
    const idx = loc.indexOf(marker);
    const tag = idx >= 0 ? loc.slice(idx + marker.length).split(/[?#]/)[0].trim() : "";

    if (!TAG_RE.test(tag)) {
      console.error(JSON.stringify({ event: "latest_resolve_failed", status: redirResp.status }));
      return jsonResponse({ error: "Failed to resolve latest release" }, 502, {
        "Cache-Control": "no-store",
      });
    }

    payload = {
      repo: `${OWNER}/${REPO}`,
      tag,
      version: tag.startsWith("v") ? tag.slice(1) : tag,
      title: `LiveDeck ${tag}`,
      notes: "",
      published_at: null,
      file: ASSET_NAME,
      size: null,
      sha256: null,
      download_url: `${url.origin}/download/${tag}/${ASSET_NAME}`,
      github_download_url: `https://github.com/${OWNER}/${REPO}/releases/download/${tag}/${ASSET_NAME}`,
      release_url: `https://github.com/${OWNER}/${REPO}/releases/tag/${tag}`,
      source,
    };
  }

  const resp = jsonResponse(payload, 200, {
    "Cache-Control": `public, max-age=${LATEST_CACHE_SECONDS}, s-maxage=${LATEST_CACHE_SECONDS}`,
  });
  ctx.waitUntil(cache.put(cacheKey, resp.clone()));
  console.log(
    JSON.stringify({
      event: "latest_cache_miss",
      source,
      tag: payload.tag,
    })
  );

  if (request.method === "HEAD") {
    return new Response(null, { status: resp.status, headers: resp.headers });
  }
  return resp;
}

async function handleDownload(request: Request, url: URL): Promise<Response> {
  const parts = url.pathname.split("/").filter(Boolean);
  // Strictly allow only /download/<tag>/LiveDeck.exe
  if (parts.length !== 3 || parts[0] !== "download" || parts[2] !== ASSET_NAME) {
    return jsonResponse({ error: "Not found" }, 404, { "Cache-Control": "no-store" });
  }
  const tag = parts[1];
  if (!TAG_RE.test(tag)) {
    return jsonResponse({ error: "Forbidden tag format" }, 403, { "Cache-Control": "no-store" });
  }

  const upstreamUrl = `https://github.com/${OWNER}/${REPO}/releases/download/${tag}/${ASSET_NAME}`;
  const upstream = await fetch(upstreamUrl, {
    method: request.method,
    redirect: "follow",
    headers: { "User-Agent": "LiveDeck-Updater/1.0" },
    cf: {
      cacheEverything: true,
      cacheTtlByStatus: {
        "200-299": DOWNLOAD_CACHE_SECONDS,
        "404": 60,
      },
    },
  });

  if (!upstream.ok) {
    console.error(JSON.stringify({ event: "download_upstream_non_ok", tag, status: upstream.status }));
    return jsonResponse(
      { error: "Release asset unavailable", tag, status: upstream.status },
      upstream.status === 404 ? 404 : 502,
      { "Cache-Control": "no-store" }
    );
  }

  const headers = new Headers(COMMON_HEADERS);
  headers.set("Content-Type", "application/octet-stream");
  headers.set("Content-Disposition", `attachment; filename="${ASSET_NAME}"`);
  headers.set("Cache-Control", `public, max-age=${DOWNLOAD_CACHE_SECONDS}, immutable`);

  const contentLength = upstream.headers.get("Content-Length");
  if (contentLength) headers.set("Content-Length", contentLength);
  const etag = upstream.headers.get("ETag");
  if (etag) headers.set("ETag", etag);

  console.log(
    JSON.stringify({
      event: "download_stream",
      method: request.method,
      tag,
      contentLength,
    })
  );

  // Stream body directly without buffering in Worker memory
  return new Response(request.method === "HEAD" ? null : upstream.body, {
    status: upstream.status,
    headers,
  });
}

export default {
  async fetch(request: Request, _env: unknown, ctx: ExecutionContext): Promise<Response> {
    if (request.method === "OPTIONS") {
      return new Response(null, { status: 204, headers: COMMON_HEADERS });
    }
    if (request.method !== "GET" && request.method !== "HEAD") {
      return jsonResponse({ error: "Method not allowed" }, 405, {
        Allow: "GET, HEAD, OPTIONS",
      });
    }

    const url = new URL(request.url);
    if (url.pathname === "/" || url.pathname === "/health") {
      return jsonResponse(
        {
          service: "livedeck-update",
          repo: `${OWNER}/${REPO}`,
          status: "ok",
          endpoints: ["/latest.json", `/download/<tag>/${ASSET_NAME}`],
        },
        200,
        { "Cache-Control": "public, max-age=60" }
      );
    }

    if (url.pathname === "/latest.json") {
      return handleLatest(request, url, ctx);
    }

    if (url.pathname.startsWith("/download/")) {
      return handleDownload(request, url);
    }

    return jsonResponse({ error: "Not found" }, 404);
  },
};
