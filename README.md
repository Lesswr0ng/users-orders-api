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
