# UML sources

Section 16 of the technical documentation asks for the diagrams to live in the repo as text, so they can be
edited and rendered anywhere. Each file below is standalone:

| File | Diagram | Render at |
| --- | --- | --- |
| `use-cases.puml` | Use cases and the role hierarchy | plantuml.com |
| `class-domain.puml` | Domain model as implemented | plantuml.com |
| `class-services.puml` | Application services and their collaborators | plantuml.com |
| `sequence-sale.puml` | Selling on instalments (with the idempotency key) | plantuml.com |
| `sequence-login.puml` | Login with admin approval | plantuml.com |
| `er.mmd` | Entity relationships, including the new tables | mermaid.live |
| `deployment.puml` | Single-PC deployment | plantuml.com |

Keep them in step with the code: the domain diagram mirrors `src/FinanceApp.Domain/Entities`, the service
diagram mirrors `src/FinanceApp.Application/Services`, and the ER diagram mirrors
`src/FinanceApp.Infrastructure/Persistence/EntityConfiguration.cs`.

Deltas from the document after implementation:

- `IdempotencyRecord` added for Section 11 retry safety (POST /sales, POST /payments).
- `ClientLedgerEntry.Sequence` added so the running balance has a stable order when one request writes
  several entries (a sale writes its debit and its paid credit together).
- `StockDocumentType` replaces the document's untyped `DocumentType` field.
- `PaymentMethod` added to match FR-OUT-1.
