/**
 * HTTP payloads shared by the portal pages. Dates and local times stay in wire format.
 * @typedef {{id:string, name:string, team:string}} Employee
 * @typedef {{employeeId:string, start:string, end:string, importId:string}} Shift
 * @typedef {{employees:Employee[], shifts:Shift[], pending:number}} Schedule
 * @typedef {{employeeId:string, date:string, start:string, end:string}} Draft
 * @typedef {{action:string, detail:string}} Evidence
 * @typedef {'Imported'|'Processing'|'Pending'|'Rejected'|'Failed'} Stage
 * @typedef {{id:string, status:'in_progress'}} Receipt
 * @typedef {{reject:boolean, rows:Draft[]}} Review
 * @typedef {object} ImportResponse
 * @property {string} id
 * @property {string} name
 * @property {string} createdAt
 * @property {string} updatedAt
 * @property {Stage} stage
 * @property {string} method
 * @property {number} count
 * @property {string|null} issue
 * @property {Draft[]} rows
 * @property {Evidence[]} trace
 * @property {boolean} [sourceExpired]
 * @property {'in_progress'|'ok'|'failed'} status
 * @property {boolean} pending
 * @typedef {{aiEnabled:boolean}} Settings
 * @typedef {{day:string, imports:number, calls:number, input:number, output:number, total:number, missing:number}} DailyUsage
 * @typedef {{from:string, to:string}} BillingPeriod
 */
export {};
