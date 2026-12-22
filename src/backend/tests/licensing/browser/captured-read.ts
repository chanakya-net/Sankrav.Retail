import type { APIResponse, Frame, Page, Request, Route } from '@playwright/test';

export interface CapturedRead {
  request: Promise<Request>;
  response: Promise<APIResponse>;
}

/**
 * Keeps the server's answer to the next matching request, which still reaches the page unchanged. Use this when a test
 * reads the body: the browser can discard the body of a finished fetch before `waitForResponse` can ask for it.
 */
export async function captureRead(page: Page, matches: (url: URL) => boolean, method = 'GET'): Promise<CapturedRead> {
  let taken = false;
  let settle: (response: APIResponse) => void;
  const answered = new Promise<APIResponse>(resolve => {
    settle = resolve;
  });
  await page.route(matches, async (route: Route) => {
    if (taken || route.request().method() !== method) return route.fallback();
    taken = true;
    const response = await route.fetch();
    await route.fulfill({ response });
    settle(response);
  });
  const request = page.waitForRequest(item => item.method() === method && matches(new URL(item.url())));
  return { request, response: request.then(() => answered) };
}

/** Opens a page and returns its own first read of a path, never one the page being left still had in flight. */
export async function openAndRead(page: Page, url: string, matches: (path: string) => boolean): Promise<APIResponse> {
  let opened = false;
  const markOpened = (frame: Frame) => {
    if (frame === page.mainFrame() && frame.url() === url) opened = true;
  };
  page.on('framenavigated', markOpened);
  try {
    const read = await captureRead(page, item => opened && matches(item.pathname));
    const [response] = await Promise.all([read.response, page.goto(url)]);
    return response;
  } finally {
    page.off('framenavigated', markOpened);
  }
}
