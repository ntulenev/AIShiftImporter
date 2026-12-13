const format = new Intl.NumberFormat('en-US');
const date = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', timeZone: 'UTC' });
/** @param {string} value */
export const day = (value) => date.format(new Date(value + 'T00:00:00Z'));
/** @param {number} value */
export const number = (value) => format.format(value);
