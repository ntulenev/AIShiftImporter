/** @type {Record<string, string>} */
const paths = {
  chart: 'M3 3v18h18M8 16v-4m5 4V5m5 11V9',
  calendar:
    'M5 5h14a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2M7 3v4m10-4v4M3 10h18M8 14h1m3 0h1m3 0h1m-9 3h1m3 0h1',
  inbox: 'M3 13l3-9h12l3 9v7H3zM3 13h5l2 3h4l2-3h5',
  history: 'M3 4v5h5M3 9a9 9 0 1 1 1 9M12 7v5l3 2',
  upload: 'M4 15v4a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4M7 9l5-5 5 5m-5-5v11',
  back: 'M15 6l-6 6 6 6',
  next: 'M9 6l6 6-6 6',
  down: 'M6 9l6 6 6-6',
  close: 'M6 6l12 12M6 18L18 6',
  grid: 'M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h6v6h-6z',
  building: 'M4 21V4h11v17M15 9h5v12M2 21h20M8 8h3m-3 4h3m-3 4h3',
  book: 'M12 6Q7 3 2 5v14q5-2 10 1 5-3 10-1V5q-5-2-10 1v14',
  arrow: 'M6 18 18 6M7 6h11v11',
  search: 'M18 10.5a7.5 7.5 0 1 1-15 0 7.5 7.5 0 1 1 15 0M16 16l5 5',
  filter: 'M3 7h3m4 0h11M3 17h11m4 0h3M10 7a2 2 0 1 1-4 0 2 2 0 0 1 4 0M18 17a2 2 0 1 1-4 0 2 2 0 0 1 4 0',
  refresh: 'M21 5v6h-6M3 19v-6h6M21 11a9 9 0 0 0-16-5M3 13a9 9 0 0 0 16 5',
  moon: 'M20 14A9 9 0 0 1 10 4a8.6 8.6 0 1 0 10 10Z',
  sun: 'M17 12a5 5 0 1 1-10 0 5 5 0 0 1 10 0M12 2v2m0 16v2M2 12h2m16 0h2M5 5l1 1m12 12 1 1M5 19l1-1M18 6l1-1',
  sunset: 'M2 17h20M5 20h14M6 17a6 6 0 0 1 12 0M12 3v5m-3-3 3 3 3-3M4 10l1 1m14 0 1-1',
  file: 'M6 3h8l5 5v13H5V3h1m8 0v6h5M9 13h6m-6 4h4',
  plus: 'M5 12h14M12 5v14',
  check: 'M4 12l5 5L20 6',
  download: 'M4 16v4h16v-4M7 10l5 5 5-5m-5 5V3',
  spark: 'M10 3q1 8 8 9-7 1-8 9-1-8-8-9 7-1 8-9M19 3v6m-3-3h6',
};

/** @param {string} name */
export const icon = (name) => `<svg aria-hidden="true" viewBox="0 0 24 24"><path d="${paths[name]}"/></svg>`;
