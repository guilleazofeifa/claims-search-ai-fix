# MYT-3108 notes

## What the agent proposed

The agent said it fixed the SQL injection by binding the search text as a parameter and by sanitising the sort
option, removing quotes and semicolons. It also removed apostrophes from the search text and switched the search to
exact matching. Its four tests passed. The review found that the fix is incomplete and breaks product rules:
removing `;` and `'` is a blacklist, so `sortBy` still reaches `ORDER BY` unchecked. For example
`(CASE WHEN (SELECT count(*) FROM claims WHERE member_id = 2) > 0 THEN amount ELSE id END)` contains neither
character and runs as a blind oracle over other members' data. Its exact matching and apostrophe stripping also break
`dental` and `O'Brien`, which FINDING.md requires to work.

## What I changed and why

- **Sort allowlist.** `sortBy` is mapped through a fixed dictionary (`date`, `amount`, `status`, case-insensitive).
  Any other value throws `ArgumentException` before the database is touched. Only the dictionary's constant column
  names are concatenated into SQL. This removes the injection rather than filtering it.
- **Sort direction.** `sortDir` accepts `asc`, `desc` or null (default `desc`). Anything else throws
  `ArgumentException`, as FINDING.md specifies. `id` is added as a tie-breaker so paging is stable.
- **Search text.** The apostrophe stripping is removed. The text is bound as a parameter as `%text%`, with `\`, `%` and
  `_` escaped and `ESCAPE '\'` on the LIKE. This restores "contains" matching and keeps `O'Brien` working. It also
  makes user wildcards literal.
- **Page guard.** A negative page throws `ArgumentOutOfRangeException`.
- **AgentTests.cs.** The agent's `Search_ExactMatchOnly_BlocksWildcardEnumeration` asserted that `dental` returns
  nothing. That contradicts FINDING.md ("contains"), so I replaced it with `Search_PartialMatch_FindsClaims`.
- **MyTests.cs.** 16 tests cover the injection payloads, the blind injection, the allowed sort values, the invalid
  direction, apostrophes, contains matching, classic injection, member scoping and wildcards.

## Evidence

- `dotnet test tests/Claims.Tests`: Passed 20 of 20 (agent tests and my tests).
- `dotnet run --project check`:
  - T1 Sorting: 4/4 checks pass
  - T2 Search: 4/4 checks pass; `100%` finds only claim 104
  - T3 Your tests: 16 tests, 16/16 pass on the fixed code, and 12 of 16 fail on the agent's version
  - T4 Notes: 3 sections written
- The 4 tests that the agent's version also passes are regression guards, not vulnerability detectors. They are:
  amount case-insensitivity, status ordering, classic `' OR 1=1 --` injection and member scoping. The 12 that fail
  on the agent's version include all six injection payloads, the blind injection and the apostrophe and contains
  checks.
