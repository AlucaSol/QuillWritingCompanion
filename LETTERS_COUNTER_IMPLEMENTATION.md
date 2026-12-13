# Lifetime letters received

Achievements now shows **Letters received:** beneath Total Words Written, using the existing header/body styling and left-page scroll bounds. New and older saves default to zero.

There was no persistent letter data or delivery implementation: Letters remains a Coming soon menu action. The new `LetterReceiptService.Receive(Guid letterId)` is the shared receipt entry point for future letter producers. Invoke `MainViewModel.Letters.Receive(stableLetterId)` on the UI dispatcher when a letter actually arrives. It returns false for a previously received identity, updates the lifetime total once, notifies the Achievements binding, and immediately saves through the existing save system. No synthetic letters or automatic letter-generation behaviour were added.

Gameplay JSON now includes `LifetimeLettersReceived` and `ReceivedLetterIds`. The latter is a permanent receipt ledger, independent of inbox content or unread/read/deleted/archived status. Future inbox deletion must not delete receipt identities or decrement the lifetime total. Both the count and ledger are removed by the existing Wipe all saved data operation; the next launch starts at zero. Receipt callbacks are disabled on reset/disposal.

Tests cover default zero, live UI updates, duplicate receipts before and after restart, saved totals, invalid IDs, independence from content counts, reset and all existing gameplay/desktop behaviour.
