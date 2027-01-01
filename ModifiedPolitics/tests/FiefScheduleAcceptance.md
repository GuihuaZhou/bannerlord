# Fief schedule runtime acceptance

Use a new pending allocation created after this change. Elections already present in an older save keep the legacy flow.

- Observe a native allocation with at least two factions. Each faction immediately lists the same settlement issue.
- Respond during the three-day participation period. Confirm that the council window starts at the response time and the notice disappears. Repeat with no response and verify automatic refusal at expiry.
- Join an AI-led faction as an ordinary member. On its saved meeting day, confirm a localized attendance inquiry appears. Accept and complete the prompts. Repeat with refusal and verify the AI still completes its meeting.
- Enter as a candidate and decline attendance. Verify the highest affordable opening ballot, capped at four votes, is retained. Confirm influence is charged only in the kingdom settlement.
- Lead a faction. Convene through the faction issue, then verify the completed result appears without opening the kingdom election. Repeat without convening and verify the deadline produces no faction nomination.
- Keep one faction pending while another completes. Verify neither the kingdom UI nor hourly processing prepares the kingdom election early.
- Complete all councils or let the player-led council expire. Verify the kingdom election starts only at the newly scheduled date, one to three days later.
- Save and load during the response period, before an AI meeting, after a completed meeting and before the kingdom election. Confirm dates and results survive and no payment or relation change repeats.
- Negotiate a prepaid support promise, then skip a player-led meeting. Confirm the promise survives into the independent kingdom ballot without a second payment.
- Cancel a decision, change faction membership, eliminate a faction or lose the settlement. Confirm no stale prompt can settle a meeting or duplicate a ballot.

Automated checks cover phase XML, deterministic dates, early responses, terminal gates, opening seeds, pricing, prepaid persistence and legacy settlement formulas. Native inquiry input, campaign events, real influence deductions and full save compatibility require these game checks.

## Independent faction council UI

- Open through the faction issue and through the AI chair attendance inquiry. Both must use the FactionCouncil movie, not the kingdom election overlay.
- Compare the copied settlement sidebar and parchment style against the mod kingdom election. Open the kingdom election afterward and verify its original four-tier voting controls still work.
- Use more than three candidates and more than four supporters. Verify horizontal card scrolling and independent vertical supporter lists.
- With short and long supporter lists, check the vertical scrollbar hides and shows appropriately. Supporter rows contain only banner, vote count and negotiation.
- Verify a final neutral card holds every zero-vote clan, including the player, in vertical order; the player's row has no negotiation button.
- Negotiate with a rival supporter and a neutral clan. The same meeting remains open, the round does not advance, and the accepted supporter moves to the correct candidate card immediately after closing negotiations.
- Verify successful gifts transfer once and are not paid again when the meeting completes. Failure changes neither money nor ballot.
- Advance rounds, answer any personal voting choice inside the same screen and verify no old multi-selection inquiry is shown. The final settlement closes the screen automatically.
- Verify Escape does not dismiss an unfinished meeting. A canceled native decision or invalid roster may terminate it without settling an incomplete result.
- Save/load during an unfinished session remains transient; the backend discards the old iterator. Full save/load recovery and actual native callback effects need in-game evidence.
