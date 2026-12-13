import assert from 'node:assert/strict';
import test from 'node:test';
import { createBilling } from '../../../src/AIShiftImporter/wwwroot/billing/billing-page.js';

function setup(t) {
  t.mock.timers.enable({ apis: ['Date'], now: Date.parse('2027-01-02T00:05:00Z') });
  const dateField = () => ({
    get valueAsNumber() { return Date.parse(this.value + 'T00:00:00Z'); },
    setCustomValidity(message) { this.error = message; },
    reportValidity: t.mock.fn(),
  });
  const from = dateField();
  const to = dateField();
  const form = {};
  const presets = [7, 30, 90].map((days) => ({
    dataset: { days: String(days) },
    classList: {
      toggle(_, active) { this.selected = active; },
      remove() { this.selected = false; },
    },
  }));
  const panel = {
    querySelector: (selector) => ({ '#from': from, '#to': to, form })[selector],
    querySelectorAll: () => presets,
  };
  const refresh = t.mock.fn();
  const billing = createBilling({ querySelector: () => panel }, refresh, {});
  function apply(first, last) {
    from.value = first;
    to.value = last;
    form.oninput();
    form.onsubmit({ preventDefault() {} });
  }
  return { billing, presets, refresh, apply, to };
}

test('the 30-day default and weekly preset both include the current UTC day across a year boundary', (t) => {
  const { billing, presets, refresh } = setup(t);
  assert.deepEqual(billing.period(), { from: '2026-12-04', to: '2027-01-02' });
  assert.equal(presets[1].classList.selected, true);
  presets[0].onclick();
  assert.deepEqual(billing.period(), { from: '2026-12-27', to: '2027-01-02' });
  assert.deepEqual(presets.map((p) => p.classList.selected), [true, false, false]);
  assert.equal(refresh.mock.callCount(), 1);
});

test('a full leap year is valid and clears the preset selection', (t) => {
  const { billing, presets, apply, refresh } = setup(t);
  apply('2024-01-01', '2024-12-31');
  assert.deepEqual(billing.period(), { from: '2024-01-01', to: '2024-12-31' });
  assert.ok(presets.every((p) => !p.classList.selected));
  assert.equal(refresh.mock.callCount(), 1);
});

for (const [reason, end] of [['reversed', '2023-12-31'], ['367 days', '2025-01-01']]) {
  test('an invalid range (' + reason + ') preserves the last report until corrected', (t) => {
    const { apply, billing, to, refresh } = setup(t);
    const previous = billing.period();
    apply('2024-01-01', end);
    assert.equal(billing.period(), previous);
    assert.equal(refresh.mock.callCount(), 0);
    assert.match(to.error, /1 to 366 days/);
    assert.equal(to.reportValidity.mock.callCount(), 1);
    apply('2024-01-01', '2024-01-01');
    assert.equal(to.error, '');
    assert.equal(refresh.mock.callCount(), 1);
    assert.deepEqual(billing.period(), { from: '2024-01-01', to: '2024-01-01' });
  });
}
