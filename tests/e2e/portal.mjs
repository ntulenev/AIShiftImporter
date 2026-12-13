import { execFileSync, spawn } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { once } from 'node:events';
import { createInterface } from 'node:readline';
import { test as base, expect } from '@playwright/test';

const connection = 'Host=127.0.0.1;Port=55436;Database=importer_demo;Username=importer;Password=local-demo';

function sql(statement) {
  execFileSync('docker', [
    'compose', 'exec', '-T', 'db', 'psql', '-X', '-v', 'ON_ERROR_STOP=1', '-U', 'importer', '-d', 'importer_demo',
  ], { input: statement, windowsHide: true });
}

async function startPortal(schema, use) {
  const host = spawn('dotnet', [
    'bin/Release/net10.0/AIShiftImporter.dll',
    '--urls=http://127.0.0.1:0',
    '--Agent:Enabled=false',
    '--Database:ConnectionString=' + connection + ';Search Path=' + schema,
    '--Logging:LogLevel:Microsoft.Hosting.Lifetime=Information',
  ], {
    cwd: 'src/AIShiftImporter',
    env: { ...process.env, OPENAI_API_KEY: '', ASPNETCORE_ENVIRONMENT: 'Production' },
    windowsHide: true,
    stdio: ['ignore', 'pipe', 'inherit'],
  });
  const closed = once(host, 'close');
  try {
    const lines = createInterface({ input: host.stdout });
    for await (const line of lines) {
      const match = line.match(/Now listening on: (http:\/\/127\.0\.0\.1:\d+)/);
      if (match) {
        await use(match[1]);
        return;
      }
    }
    throw new Error('The portal exited before opening its HTTP listener.');
  } finally {
    host.kill();
    await closed;
  }
}

export const test = base.extend({
  seed: async ({}, use) => {
    const schema = 'ui_' + randomUUID().replaceAll('-', '');
    sql('CREATE SCHEMA ' + schema);
    try {
      await use({ schema, execute: (statement) => sql('SET search_path TO ' + schema + ';\n' + statement) });
    } finally {
      sql('SET client_min_messages TO warning; DROP SCHEMA ' + schema + ' CASCADE');
    }
  },
  baseURL: async ({ seed }, use) => startPortal(seed.schema, use),
  page: async ({ page }, use) => {
    const errors = [];
    page.on('pageerror', (error) => errors.push(error.message));
    await page.clock.setFixedTime(new Date('2026-12-17T01:00:00Z'));
    await use(page);
    expect(errors).toEqual([]);
  },
});

export { expect };

export async function upload(page, name, text) {
  await page.getByRole('button', { name: 'Import file' }).click();
  const form = page.getByRole('dialog');
  await expect(form).toContainText('AI is off');
  await form.locator('input[type=file]').setInputFiles({ name, mimeType: 'text/plain', buffer: Buffer.from(text) });
  await expect(form).toContainText(name);
  await form.getByRole('button', { name: 'Start import' }).click();
  return page.getByRole('dialog', { name: 'Import details' });
}
