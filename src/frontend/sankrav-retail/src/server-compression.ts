import { join } from 'node:path';
import { brotliCompressSync, gzipSync } from 'node:zlib';
import express, { type Request, type RequestHandler, type Response } from 'express';

/**
 * The encodings `scripts/compress-build.mjs` writes, smallest first. Each is asked for on its own:
 * browsers rank them all equally, and a joint question answers with the first one they list (gzip).
 */
const ENCODINGS = ['br', 'gzip'] as const;

type Encoding = (typeof ENCODINGS)[number];

/**
 * Serves the copies made at build time from `<compressedFolder>/<encoding>/`, which repeat the paths
 * of the browser folder. A file without a copy falls through to the next handler. Mount these after
 * the API proxy: only public build output may be compressed here, never an API answer.
 */
export function serveCompressedCopies(
  compressedFolder: string,
  setFileHeaders: (res: Response, root: string, path: string) => void,
): RequestHandler[] {
  return ENCODINGS.map((encoding) => {
    const root = join(compressedFolder, encoding);
    const serveCopy = express.static(root, {
      maxAge: '1y',
      index: false,
      redirect: false,
      setHeaders: (res: Response, path) => {
        res.setHeader('Content-Encoding', encoding);
        setFileHeaders(res, root, path);
      },
    });

    return (req, res, next) => {
      if (!req.acceptsEncodings(encoding)) {
        next();
        return;
      }
      serveCopy(req, res, next);
    };
  });
}

/** Answers with the application shell, compressed once here because it is served from memory. */
export function createShellSender(shell: Buffer): (req: Request, res: Response) => void {
  const copies: Record<Encoding, Buffer> = { br: brotliCompressSync(shell), gzip: gzipSync(shell) };

  return (req, res) => {
    const encoding = ENCODINGS.find((candidate) => req.acceptsEncodings(candidate));
    res.vary('Accept-Encoding');
    if (encoding) {
      res.setHeader('Content-Encoding', encoding);
    }
    res.type('html').send(encoding ? copies[encoding] : shell);
  };
}
