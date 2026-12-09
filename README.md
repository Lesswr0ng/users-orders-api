# UsersOrders: .NET Web API + MongoDB replica set + Redis + Nginx

Prerequisite: Docker Desktop. You don't need to install MongoDB, Redis or Nginx; they run in containers.
To run the API from Rider you also need the .NET 10 SDK.

## Run everything

```
docker compose up --build
```

- API through Nginx: http://localhost:5000/api/users
- OpenAPI spec: http://localhost:5000/openapi/v1.json
- Requests: `src/UsersOrders.Api/UsersOrders.http` (open in Rider)
- Load-balancing and concurrency test: `pwsh ./scripts/concurrency-test.ps1`

Start clean (deletes the Mongo volumes, so the data is seeded again):

```
docker compose down -v
```

## Architecture

```
client -> nginx:5000 -> api1 | api2 | api3 -> Redis (cache)
                                            -> Mongo rs0: mongo1 (PRIMARY) / mongo2 / mongo3
```

- Writes always go to the primary.
- Reads: api1 reads from mongo1, api2 from mongo2, api3 from mongo3 (read preference tags).
- `mongo-init` (`mongo/init.js`) initiates the replica set, creates the indexes and seeds 50 users and 300 orders.

## Run the API from Rider (debugging)

```
docker compose up mongo1 mongo2 mongo3 mongo-init redis
```

Then run the project from Rider. `appsettings.json` already points to `localhost:27017` (directConnection) and `localhost:6379`.
MongoDB Compass connects with: `mongodb://localhost:27017/?directConnection=true`

## Endpoints

| Method | Route | |
|---|---|---|
| GET | /api/users?name=&email=&city=&sortBy=name\|createdAt&desc=&page=&pageSize= | list + filters |
| GET | /api/users/{id} | cached |
| POST | /api/users | |
| PUT | /api/users/{id} | body has `version`; returns 409 if it is stale |
| DELETE | /api/users/{id} | also deletes the user's orders (transaction) |
| GET | /api/users/{id}/orders | filters as for orders |
| GET | /api/orders?userId=&status=&product=&minTotal=&maxTotal=&from=&to=&sortBy=createdAt\|total&desc=&page=&pageSize= | |
| GET | /api/orders/{id} | cached |
| POST | /api/orders | |
| PUT | /api/orders/{id} | body has `version` |
| DELETE | /api/orders/{id} | |

## Tests

```
dotnet test tests/UsersOrders.UnitTests --filter "Category!=Demo"   # 5 unit tests (mocks, no Docker)
dotnet test tests/UsersOrders.IntegrationTests                      # 5 integration tests (Docker must be running)
```

The integration tests start a real MongoDB (single-node replica set) and Redis with Testcontainers.

## CI/CD (`.github/workflows/ci-cd.yml`)

`test` → `build-and-push` → `deploy`. Each job runs only if the previous one succeeded:

1. **test**: build, then the 5 unit and 5 integration tests. On every push and pull request.
2. **build-and-push**: builds the images `api`, `gateway`, `mongo` and `mongo-init` and pushes them to `ghcr.io/lesswr0ng/users-orders-api/...`. Only on `main`.
3. **deploy**: points the Azure container apps to the new images. Runs only when the repository variable `DEPLOY_ENABLED` is `true`.

**Failing test demo:** go to Actions → CI/CD → Run workflow and tick `run_failing_demo`. The intentionally failing test fails, so `build-and-push` and `deploy` are skipped.

## Azure deployment

```
gateway (public HTTPS) → api1 | api2 | api3 (internal HTTP) → redis, mongo1/2/3 (internal TCP)
```

Every component is a separate Azure Container App in one environment inside a VNet. The VNet is needed for TCP ingress.

One-time setup:
1. Push to `main` so CI pushes the images, then make the 4 packages Public (GitHub profile → Packages → package → Package settings → Change visibility).
2. In Azure Cloud Shell (Bash), run:
   `git clone https://github.com/Lesswr0ng/users-orders-api && bash users-orders-api/deploy/azure/setup.sh`
3. Run the `az ad sp create-for-rbac ...` command that the script prints at the end, then save its JSON output as the repo secret `AZURE_CREDENTIALS`.
4. Add the repo variable `DEPLOY_ENABLED` = `true` (Settings → Secrets and variables → Actions → Variables).

After that, every push to `main` that passes the tests deploys automatically.

To delete everything (and stop the costs): `az group delete -n users-orders-rg --yes`
