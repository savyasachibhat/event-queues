# Order Events — Message Queues & Event-Driven Design

An order processing pipeline built with ASP.NET Core 10, RabbitMQ, and SQL Server. This is project 6 of a [backend portfolio](../ROADMAP.md). The focus here is event-driven design itself: one event, several independent reactions, and what it actually takes to make failure handling (retries, dead-letter queues) work correctly.

## What this project shows

- **One event, three independent consumers.** Placing an order publishes a single `OrderPlacedEvent` to a topic exchange. Three separate queues are bound to it — inventory, notifications, and payment — each with its own consumer, each completely unaware the other two exist. This is the actual point of event-driven design: the order-placement code doesn't call "reserve stock" or "send a notification" directly; it just announces that an order happened, and whoever cares can react.
- **Delayed retries without a plugin.** RabbitMQ has no built-in "retry this message in 5 seconds" feature. This uses the standard trick: a failed payment message gets dead-lettered to a "waiting room" queue with a 5-second TTL and no consumer; once the TTL expires, RabbitMQ dead-letters it *again*, this time back to the original exchange, which redelivers it to the payment queue for another attempt.
- **A real dead-letter queue, not just a retry log.** Once the payment processor's own retry limit is exhausted, it publishes the message directly to a final `orders.payment.dlq` queue — nothing consumes from it automatically. It sits there for manual inspection (or alerting, in a real system), visible in the RabbitMQ management UI.
- **Controllable failure, same as the background-jobs project.** `simulatePaymentFailuresBeforeSuccess` lets a demo reliably show "recovered after retrying" or "gave up and landed in the dead-letter queue" on demand, instead of hoping for bad luck.

## A real bug found while testing this (and the fix)

Placing an order and checking it a moment later showed `inventoryStatus`, `notificationStatus`, and `paymentStatus` all `"Done"` — but the overall order `status` stayed `"Placed"` instead of flipping to `"Completed"`. Every individual piece worked; the thing that was supposed to notice "all three are done now" didn't.

The cause: each consumer runs with its **own** `DbContext` (a fresh one per message, in its own scope). The completion check re-read the order with `FindAsync` — but `FindAsync` returns whatever this *specific* context already has tracked in memory, not a fresh read from the database. Since this context only ever modified its own field, its copy of the *other two* fields was stale, frozen at whatever they were when this context first loaded the row — even though the database itself already had all three marked `Done` by the time this check ran, just via two other contexts.

The fix: the completion check now reads with `AsNoTracking()`, which forces a real query against current database state instead of returning a cached copy. A regression test (`OrderCompletionCheckerTests`) reproduces this exactly — three separate `DbContext` instances, each completing one part, same as three independent consumers really would — and fails without the fix.

## Queue topology

```
                    ┌─────────────────┐
  POST /api/orders  │  orders          │  (topic exchange)
  ────────────────► │  routing key:    │
                    │  order.placed    │
                    └────────┬─────────┘
                 ┌───────────┼───────────────┐
                 ▼           ▼               ▼
        orders.inventory  orders.notifications  orders.payment
                                                      │
                                     ┌── success ──► ack
                                     │
                                     ├── transient failure ──► nack (no requeue)
                                     │         │
                                     │         ▼
                                     │   orders.retry (exchange)
                                     │         │
                                     │         ▼
                                     │   orders.payment.retry
                                     │   (5s TTL, no consumer -
                                     │    dead-letters back to
                                     │    "orders" on expiry)
                                     │
                                     └── attempts exhausted ──► publish directly to
                                               orders.payment.dlq (final, unconsumed)
```

## Running locally

You need the .NET 10 SDK, SQL Server LocalDB, and a running RabbitMQ broker on `localhost:5672`.

**Option 1 — Native Windows install (recommended):**
1. Install **Erlang/OTP 27+** (e.g. `winget install --exact --id Erlang.ErlangOTP`).
2. Download and run the official **RabbitMQ** Windows installer (`rabbitmq-server-<version>.exe`) from the [RabbitMQ releases page](https://github.com/rabbitmq/rabbitmq-server/releases/latest).
3. Enable the management UI from an Administrator prompt (in RabbitMQ's `sbin` folder), then restart the service:
```bash
set ERLANG_HOME=C:\Program Files\Erlang OTP
rabbitmq-plugins enable rabbitmq_management
net stop RabbitMQ && net start RabbitMQ
```

**Option 2 — Docker:**
```bash
docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:4-management
```

The default connection string (`amqp://guest:guest@localhost:5672/`) connects directly to `localhost`. The RabbitMQ management UI is at `http://localhost:15672` (login `guest`/`guest`) — useful for watching the retry queue and dead-letter queue fill up live.

If RabbitMQ isn't reachable, the API still starts — placing an order will fail until a connection is available, same "ready to connect, don't require it" approach used for SQL Server in every other project here.

```bash
cd src/OrderEvents.Api
dotnet run
```

Swagger: `http://localhost:5811/swagger` (port may vary — check `launchSettings.json`).

## API

| Method | Route | What it does |
|---|---|---|
| POST | `/api/orders` | Place an order — publishes `OrderPlacedEvent` |
| GET | `/api/orders` | List the 50 most recent orders |
| GET | `/api/orders/{id}` | Get one order's combined status across all three consumers |

`CreateOrderRequest` takes `customerName`, `totalAmount`, and `simulatePaymentFailuresBeforeSuccess` (0-3; 3 or more exhausts all attempts and lands in the dead-letter queue).

## Tests

```bash
cd backend
dotnet test
```

9 tests: the payment processor's three outcomes (immediate success, recovers after retries, permanently fails), the completion-checker regression test described above, an order that's already permanently failed never getting flipped back to completed, and API-level tests (order creation publishes the right event, 404 for an unknown order, clamping an out-of-range failure count).

These run with the `Testing` environment: fully in-memory EF Core, and an `InMemoryEventBus` that records published events instead of connecting to a real broker — consistent with every other project here, no live RabbitMQ needed to run the suite. The consumers themselves (real RabbitMQ message handling) aren't started in tests; their actual processing logic is exactly what the processor unit tests exercise directly.

## Tools, packages & software

**Software & runtime**

| Item | Version | Why it's used |
|---|---|---|
| .NET SDK / ASP.NET Core | `net10.0` | Builds and runs the API and background queue consumers |
| SQL Server LocalDB | Local dev | Stores orders and the status of each independent consumer |
| Erlang/OTP | `29.2` | Runtime required to run RabbitMQ natively on Windows |
| RabbitMQ Server (with Management UI plugin) | `4.4.2` (or Docker `rabbitmq:4-management`) | Message broker handling exchanges, retry TTL queues, and the dead-letter queue (`5672` AMQP, `15672` web UI) |
| `dotnet-ef` (local tool) | `10.0.1` | Creates and applies database migrations for this repo only (see `dotnet-tools.json`) |

**Backend packages**

| Package | Version | Why it's used |
|---|---|---|
| `RabbitMQ.Client` | `7.3.1` | Official .NET client for declaring exchanges/queues, publishing events, and consuming messages |
| `Microsoft.EntityFrameworkCore.SqlServer` | `10.0.1` | Connects Entity Framework Core to SQL Server |
| `Microsoft.EntityFrameworkCore.InMemory` | `10.0.1` | Used by `Program.cs` in the `Testing` environment so tests need no SQL Server |
| `Microsoft.EntityFrameworkCore.Design` | `10.0.1` | Lets `dotnet-ef` generate migrations from our C# models |
| `Swashbuckle.AspNetCore` | `11.0.1` | Serves Swagger UI for placing orders and checking consumer statuses |
| `System.Security.Cryptography.Pkcs` | `9.0.23` | Explicit version pin for cryptographic support needed by SQL Server libraries |

**Testing packages**

| Package | Version | Why it's used |
|---|---|---|
| `xunit` | `2.9.3` | Runs processor unit tests, the completion-checker regression test, and API tests |
| `xunit.runner.visualstudio` | `3.1.4` | Lets `dotnet test` and Visual Studio discover and run xUnit tests |
| `Microsoft.NET.Test.Sdk` | `17.14.1` | Core test runner platform used by `dotnet test` |
| `Microsoft.AspNetCore.Mvc.Testing` | `10.0.1` | Boots the real API in memory using `InMemoryEventBus` instead of a live broker |
| `Microsoft.EntityFrameworkCore.InMemory` | `10.0.1` | Replaces SQL Server during tests so `dotnet test` needs no real database |
| `coverlet.collector` | `6.0.4` | Collects code coverage data when running tests |

## Folder structure

```
backend/
  OrderEvents.slnx
  dotnet-tools.json
  src/OrderEvents.Api/
    Controllers/
    Data/                 # DbContext, migrations
    Events/                # the message contract
    Messaging/             # connection, topology, publisher, consumers, in-memory test bus
    Models/
      Entities/
      Dtos/
    Processors/            # the actual per-event logic - no RabbitMQ in sight
  tests/OrderEvents.Tests/
    Unit/
    Integration/
```

## Next steps (not yet done)

Docker, automatic testing on every push (CI/CD), and putting this online with a live link — still to do for every project in the portfolio, see [ROADMAP.md](../ROADMAP.md).
