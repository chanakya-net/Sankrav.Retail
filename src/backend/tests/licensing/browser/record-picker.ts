import { expect, type Locator } from '@playwright/test';

/** Opens a record field. Its panel is an overlay outside the field, so it is found by the id the field announces. */
export async function openRecordPanel(trigger: Locator): Promise<Locator> {
  await trigger.click();
  await expect(trigger).toHaveAttribute('aria-controls', /.+/);
  return trigger.page().locator('[id="' + await trigger.getAttribute('aria-controls') + '"]');
}

/** Choose an actual server-returned option. The empty-query path exercises the same browse flow as an operator. */
export async function chooseRecord(trigger: Locator, recordId: string, browseOnly = false): Promise<void> {
  const panel = await openRecordPanel(trigger);
  if (!browseOnly) await panel.getByRole('searchbox').fill(recordId);
  const option = panel.locator('[data-record-id="' + recordId + '"]');
  if (browseOnly) {
    while (true) {
      await expect(panel).toHaveAttribute('aria-busy', 'false');
      if (await option.count()) break;
      const more = panel.getByRole('button', { name: /more/i });
      if (!await more.count()) break;
      await more.click();
    }
  }
  await expect(option).toBeVisible();
  await option.click();
}
