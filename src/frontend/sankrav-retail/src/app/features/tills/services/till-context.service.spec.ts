import { TillVerificationStore } from './till-verification-store';
import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { IDBFactory } from 'fake-indexeddb';
import { beforeEach, afterEach, describe, it, expect, vi } from 'vitest';
import { AuthService } from '../../../core/auth/auth.service';
import { TillContextService } from './till-context.service';
import { TillSettingsEvents } from './till-settings-events.service';
import type { TillSession } from './till.models';
import { requiredValue } from '../../../../../tests/helpers/required-value';
const today = () =>
  new Intl.DateTimeFormat('en-CA', {
    timeZone: 'Asia/Kolkata',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).format(new Date());
const auth = signal({
  user: { id: 'u' },
  activeShopId: 's',
  shops: [{ shopId: 's', role: 'Owner' }],
});
const tick = () => new Promise((r) => setTimeout(r, 20));
const session = () =>
  ({
    id: 'drawer',
    cashierId: 'u',
    businessDate: today(),
    businessTimeZoneId: 'Asia/Kolkata',
    state: 'Open',
  }) as TillSession;
function setup() {
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: AuthService, useValue: { session: auth } },
    ],
  });
  const context = TestBed.inject(TillContextService);
  TestBed.tick();
  return { context, http: TestBed.inject(HttpTestingController) };
}
async function verify(context: TillContextService, http: HttpTestingController) {
  await tick();
  (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/capabilities')))).flush({
    enabled: true,
    mixedTenderEnabled: false,
    businessDate: today(),
  });
  await tick();
  (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/sessions')))).flush({
    items: [session()],
    page: 1,
    pageSize: 20,
    totalCount: 1,
  });
  await tick();
}
// eslint-disable-next-line max-lines-per-function -- Keep Vitest registration order and the shared suite scope intact.
describe('TillContextService verified owner selection', () => {
  beforeEach(() => {
    vi.stubGlobal('indexedDB', new IDBFactory());
    auth.set({ user: { id: 'u' }, activeShopId: 's', shops: [{ shopId: 's', role: 'Owner' }] });
  });
  afterEach(() => {
    TestBed.resetTestingModule();
    vi.unstubAllGlobals();
  });
  it('forgets cached offline selection after a shop setting changes and ignores an older refresh', async () => {
    const { context, http } = setup();
    await verify(context, http);
    context.select('drawer');
    await context.offlineEvidence(1, 10);
    const older = context.refresh();
    await tick();
    const oldRequest = http.expectOne((r) => r.url.endsWith('/capabilities'));
    TestBed.inject(TillSettingsEvents).publish('s');
    await tick();
    expect(context.selected()).toBeNull();
    const freshRequest = http.expectOne((r) => r.url.endsWith('/capabilities'));
    freshRequest.flush({ enabled: false, mixedTenderEnabled: false, businessDate: today() });
    await tick();
    oldRequest.flush({ enabled: true, mixedTenderEnabled: false, businessDate: today() });
    await older;
    expect(context.enabled()).toBe(false);
    expect(context.sessions()).toEqual([]);
    const cached = await TestBed.inject(TillVerificationStore).load({ userId: 'u', shopId: 's' });
    expect(cached?.capability.enabled).toBe(false);
    http.expectNone((r) => r.url.endsWith('/sessions'));
    http.verify();
  });
  it('refuses offline finalization if settings change while selection persistence is pending', async () => {
    const { context, http } = setup();
    await verify(context, http);
    let release!: () => void;
    const pendingSave = new Promise<void>((resolve) => {
      release = resolve;
    });
    vi.spyOn(TestBed.inject(TillVerificationStore), 'save').mockReturnValueOnce(pendingSave);
    context.select('drawer');
    const evidence = context.offlineEvidence(1, 10);
    TestBed.inject(TillSettingsEvents).publish('s');
    await tick();
    http
      .expectOne((r) => r.url.endsWith('/capabilities'))
      .flush({ enabled: false, mixedTenderEnabled: false, businessDate: today() });
    await tick();
    release();
    await expect(evidence).rejects.toThrow('tills.capabilityUnknown');
    http.verify();
  });
  it('auto-selects own same-day open drawer and never auto-selects overdue or another cashier', async () => {
    const { context, http } = setup();
    await tick();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/capabilities')))).flush({
      enabled: true,
      mixedTenderEnabled: false,
      businessDate: today(),
    });
    await tick();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/sessions')))).flush({
      items: [
        { ...session(), id: 'other-user', cashierId: 'someone-else' },
        { ...session(), id: 'overdue-own', businessDate: '2026-01-01' },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 2,
    });
    await tick();
    expect(context.selected()).toBeNull();
    expect(() => context.saleEvidence(1, 10)).toThrow();

    const refreshed = context.refresh();
    await tick();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/capabilities')))).flush({
      enabled: true,
      mixedTenderEnabled: false,
      businessDate: today(),
    });
    await tick();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/sessions')))).flush({
      items: [session()],
      page: 1,
      pageSize: 20,
      totalCount: 1,
    });
    await refreshed;
    expect(context.selected()?.id).toBe('drawer');
    expect(await context.offlineEvidence(1, 10)).toEqual({
      till: { sessionId: 'drawer' },
      tillBusinessDate: today(),
      tillCashierId: 'u',
      tenderLines: [{ method: 'Cash', appliedAmount: 10 }],
    });
    http.verify();
  });

  it('filters trading sessions strictly to the signed-in cashier for every role including Owner', async () => {
    const { context, http } = setup();
    await tick();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/capabilities')))).flush({
      enabled: true,
      mixedTenderEnabled: false,
      businessDate: today(),
    });
    await tick();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/sessions')))).flush({
      items: [{ ...session(), id: 'staff-drawer', cashierId: 'staff-1' }, session()],
      page: 1,
      pageSize: 20,
      totalCount: 2,
    });
    await tick();
    expect(context.sessions().map((x) => x.id)).toEqual(['drawer']);
    expect(context.selected()?.id).toBe('drawer');
    http.verify();
  });
  it('restores a previously verified own drawer after offline reload without opening it', async () => {
    let { context, http } = setup();
    await verify(context, http);
    context.select('drawer');
    await context.offlineEvidence(1, 10);
    TestBed.resetTestingModule();
    ({ context, http } = setup());
    await tick();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/capabilities')))).error(
      new ProgressEvent('offline'),
    );
    await tick();
    expect((await context.offlineEvidence(1, 10))['till']?.sessionId).toBe('drawer');
    http.expectNone((r) => r.method === 'POST');
    http.verify();
  });
  it('does not manufacture known disabled capability after network failure', async () => {
    const { context, http } = setup();
    await tick();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/capabilities')))).error(
      new ProgressEvent('offline'),
    );
    await tick();
    expect(context.capability()).toBeNull();
    await expect(context.offlineEvidence(1, 10)).rejects.toThrow();
    http.verify();
  });
  it('refuses overdue or another cashier for both online and offline trading', async () => {
    const { context, http } = setup();
    await verify(context, http);
    context.select('drawer');
    context.selected.update((s) => ({ ...requiredValue(s), businessDate: '2026-01-01' }));
    expect(() => context.posting()).toThrow('tills.sessionRequired');
    await expect(context.offlineEvidence(1, 10)).rejects.toThrow();
    context.selected.set({ ...session(), cashierId: 'other' });
    expect(() => context.posting()).toThrow('tills.ownSessionRequired');
    await expect(context.offlineEvidence(1, 10)).rejects.toThrow('tills.ownSessionRequired');
    http.verify();
  });
  it('clears selection/capability on scope switch and ignores the left owner response', async () => {
    const { context, http } = setup();
    await tick();
    const old = await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/capabilities')));
    auth.set({ user: { id: 'v' }, activeShopId: 'other', shops: [] });
    TestBed.tick();
    old.flush({ enabled: true, mixedTenderEnabled: false, businessDate: today() });
    await tick();
    expect(context.selected()).toBeNull();
    expect(context.capability()).toBeNull();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/capabilities')))).error(
      new ProgressEvent('offline'),
    );
    await tick();
    await expect(context.offlineEvidence(1, 10)).rejects.toThrow();
    http.verify();
  });
  it('freezes the selected offline drawer before waiting for its verification write', async () => {
    const { context, http } = setup();
    await verify(context, http);
    let release!: () => void;
    const barrier = new Promise<void>((r) => (release = r));
    const store = TestBed.inject(TillVerificationStore);
    const real = store.save.bind(store);
    vi.spyOn(store, 'save').mockImplementation(async (value) => {
      await barrier;
      await real(value);
    });
    context.select('drawer');
    const frozen = context.offlineEvidence(1, 10);
    context.selected.set({ ...session(), id: 'different' });
    release();
    expect((await frozen).till?.sessionId).toBe('drawer');
    http.verify();
  });
  it('keeps explicit drawer choices reachable beyond the first session page', async () => {
    const { context, http } = setup();
    await tick();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/capabilities')))).flush({
      enabled: true,
      mixedTenderEnabled: false,
      businessDate: today(),
    });
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/sessions')))).flush({
      items: [session()],
      page: 1,
      pageSize: 1,
      totalCount: 2,
    });
    (
      await vi.waitFor(() =>
        http.expectOne((r) => r.url.endsWith('/sessions') && r.params.get('page') === '2'),
      )
    ).flush({ items: [{ ...session(), id: 'second-page' }], page: 2, pageSize: 1, totalCount: 2 });
    await tick();
    context.select('second-page');
    expect((await context.offlineEvidence(1, 10)).till?.sessionId).toBe('second-page');
    http.verify();
  });
  it('keeps enabled true when offline after a previously verified load', async () => {
    const { context, http } = setup();
    await verify(context, http);
    expect(context.enabled()).toBe(true);
    TestBed.resetTestingModule();

    const reloaded = setup();
    await tick();
    (await vi.waitFor(() => reloaded.http.expectOne((r) => r.url.endsWith('/capabilities')))).error(
      new ProgressEvent('offline'),
    );
    await tick();
    expect(reloaded.context.enabled()).toBe(true);
    expect(reloaded.context.error()).toBe(true);
    reloaded.http.verify();
  });
  it('replaces a preserved other-user or overdue selection with own same-day session on refresh', async () => {
    const { context, http } = setup();
    await verify(context, http);

    context.selected.set({ ...session(), id: 'foreign-drawer', cashierId: 'other-user' });
    const firstRefresh = context.refresh();
    await tick();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/capabilities')))).flush({
      enabled: true,
      mixedTenderEnabled: false,
      businessDate: today(),
    });
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/sessions')))).flush({
      items: [{ ...session(), id: 'foreign-drawer', cashierId: 'other-user' }, session()],
      page: 1,
      pageSize: 20,
      totalCount: 2,
    });
    await firstRefresh;
    expect(context.selected()?.id).toBe('drawer');

    context.selected.set({ ...session(), id: 'overdue-drawer', businessDate: '2026-01-01' });
    const secondRefresh = context.refresh();
    await tick();
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/capabilities')))).flush({
      enabled: true,
      mixedTenderEnabled: false,
      businessDate: today(),
    });
    (await vi.waitFor(() => http.expectOne((r) => r.url.endsWith('/sessions')))).flush({
      items: [{ ...session(), id: 'overdue-drawer', businessDate: '2026-01-01' }, session()],
      page: 1,
      pageSize: 20,
      totalCount: 2,
    });
    await secondRefresh;
    expect(context.selected()?.id).toBe('drawer');
    http.verify();
  });
});
