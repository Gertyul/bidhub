# 0006. Lots and moderation

Date: 2026-12-29. Status: accepted.

## Where the price and time live

**Until a moderator decides, the MongoDB document is the only source of truth.** It holds the text, the attributes, the starting price, the times and the status. Every change by the seller is one atomic operation on one document, so there is no second store to disagree with.

**The decision and the approved terms belong to PostgreSQL.** One transaction writes the decision with a copy of the price and times, the audit entry and, on approval, a `LotApproved` event in the outbox. The Auctions module will create its auction from that event. The current price and extended end time will exist only there, and MongoDB will keep a copy for filtering and sorting.

**Prices are whole dollars stored in cents,** because bids are made in whole dollars.

## How the two databases stay consistent

1. The server reads the lot. It must be `InReview` with the `submission` number that the moderator reviewed.
2. The PostgreSQL transaction commits. A unique key on lot and submission lets only one decision through, and the other moderator gets 409 `lot_already_decided`.
3. The server updates the MongoDB document only if it is still `InReview` with the same submission, and then sets `applied_at` on the decision.

If step 3 fails, the moderator still gets a success response, because the decision is saved. Worker looks for decisions without `applied_at` and repeats step 3, which is safe to repeat. Until then the lot stays `InReview`, so it can be neither edited nor decided again.

**MongoDB writes wait for the journal.** Otherwise a crash could lose the update after `applied_at` has been saved.

**A failing decision does not hold up the others.** Each one is handled in its own transaction. After an error it is logged and postponed, first for 5 seconds, then twice as long each time, up to 5 minutes. Several Worker instances share the rows through `FOR UPDATE SKIP LOCKED`.

**The lot may be missing from MongoDB.** After a return this is normal, because the seller may already have deleted the lot, and the decision is closed. After an approval it means lost data: `failed_at` is set, one error is logged and there are no more retries. Once the document is restored, clear `failed_at` by hand.

## Other decisions

**Deleting is final and conditional.** The owner, the status and the version are checked by the delete operation itself, so a simultaneous submission cannot slip in between. Decisions and audit entries are kept.

**Owners, moderators and the public use different endpoints.** `GET /api/lots/{id}` returns only scheduled lots and always the same fields, even to the owner. A mistake in a role check therefore cannot expose a return reason. The public query reads only public fields from MongoDB.

**`version` protects against an outdated window.** Editing, submitting and deleting require the version that the seller saw.

**`Lot.PublicStatuses` is the only list of public statuses.** The catalogue, the public lot and public photos all use it.

**Every approved lot gets the next number.** It comes from a PostgreSQL sequence inside the decision transaction and goes into the `LotApproved` event. Numbers are never reused, and a rolled back decision leaves a gap. The column takes a number by default, so the previous version can still approve lots after the migration. It does not copy the number to MongoDB: before going forward again, clear `applied_at` of those decisions, and `migrate` applies them once more.

**Started lots leave the catalogue but keep their page.** Bidding does not exist yet, so a lot whose time has come cannot be shown as live. The list hides it, and a direct link still opens it and says that bidding has not opened.

**The catalogue response includes counts by category.** They use the same search and filters but ignore the chosen category, so that a visitor sees where else the search finds something.

**Demo lots exist only in Development.** `migrate` creates them for the demo seller through the ordinary creation, photo, submission and approval steps. For every demo lot that has started, the next `migrate` adds a new copy. It touches only the lots that it created itself, and refuses to run in any other environment.

**Attributes are defined in code.** Each category lists its keys, types and limits. Only these keys can become field names in a query, and values are typed, so a request cannot add MongoDB operators. Unknown filters are rejected.

**Search uses a normalized copy of the title, the description and the text attributes.** MongoDB ignores accents when it looks up words but not when it matches a phrase. The query is a list of one-word phrases, so that every word must be present, and "cloisonne" has to find "Cloisonné". Accents are removed with our own letter table, because .NET normalization has no effect in the Alpine image, which ships without ICU. `InvariantGlobalization` is set in `Directory.Build.props` for every process and test, so tests on any machine behave like the image.

**The audit log belongs to the module.** Modules do not write to each other's tables, so disputes will have their own log.

**Descriptions are plain text.** They are stored as entered and must be rendered as text.

## Consequences

- Events must be published only after `applied_at` is set. The outbox row has the same id as its decision, so the two can be joined. Otherwise an auction could appear for a lot that is missing from MongoDB.
- An approved lot may appear in the catalogue a little later than the moderator's response.
- A seller role works after the next token refresh, as described in [0002](0002-authentication.md).
- Changing the definition of an existing index requires dropping it first.
- Search matches whole words. There is no search by part of a word or with typos.
- Adding a second public status, such as `Active`, breaks text search until the `status_text` index changes. MongoDB accepts a compound text index only when its prefix is compared with one value.
- Photos are described in [0007](0007-lot-photos.md). They follow the same rules: they change only in `Draft` and `Returned`, and at least one is required for submission.
