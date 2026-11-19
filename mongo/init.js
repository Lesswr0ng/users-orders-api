// Runs once in the "mongo-init" container: mongosh --nodb /scripts/init.js
// 1) initiate replica set rs0   2) wait for primary   3) indexes   4) seed data (only if empty)

function connectWithRetry(uri) {
  for (let i = 0; i < 60; i++) {
    try {
      const conn = new Mongo(uri);
      conn.getDB('admin').runCommand({ ping: 1 });
      return conn;
    } catch (e) {
      print(`waiting for ${uri} ...`);
      sleep(2000);
    }
  }
  throw new Error(`could not connect to ${uri}`);
}

// ---------- 1. Replica set ----------
const node1 = connectWithRetry('mongodb://mongo1:27017/?directConnection=true&serverSelectionTimeoutMS=2000');
connectWithRetry('mongodb://mongo2:27017/?directConnection=true&serverSelectionTimeoutMS=2000');
connectWithRetry('mongodb://mongo3:27017/?directConnection=true&serverSelectionTimeoutMS=2000');

const admin = node1.getDB('admin');

let initialized = false;
try {
  initialized = admin.runCommand({ replSetGetStatus: 1 }).ok === 1;
} catch (e) {
  initialized = false;
}

if (!initialized) {
  print('initiating replica set rs0');
  admin.runCommand({
    replSetInitiate: {
      _id: 'rs0',
      members: [
        // tags let each API instance read from "its own" node (readPreference tags)
        { _id: 0, host: 'mongo1:27017', priority: 2, tags: { node: '1' } },
        { _id: 1, host: 'mongo2:27017', priority: 1, tags: { node: '2' } },
        { _id: 2, host: 'mongo3:27017', priority: 1, tags: { node: '3' } }
      ]
    }
  });
} else {
  print('replica set already initialized');
}

// ---------- 2. Wait for a primary ----------
for (let i = 0; i < 60; i++) {
  if (admin.runCommand({ hello: 1 }).isWritablePrimary) break;
  print('waiting for mongo1 to become PRIMARY ...');
  sleep(2000);
}

const appDb = node1.getDB('usersorders');

// ---------- 3. Indexes (idempotent) ----------
appDb.users.createIndex({ email: 1 }, { unique: true });
appDb.users.createIndex({ city: 1 });
appDb.orders.createIndex({ userId: 1 });
appDb.orders.createIndex({ status: 1, createdAt: -1 });
appDb.orders.createIndex({ total: 1 });

// ---------- 4. Seed ----------
if (appDb.users.countDocuments() > 0) {
  print('data already present, skipping seed');
  quit(0);
}

const firstNames = ['Ion', 'Maria', 'Andrei', 'Elena', 'Victor', 'Ana', 'Mihai', 'Cristina', 'Dan', 'Irina'];
const lastNames = ['Popescu', 'Rusu', 'Ceban', 'Lungu', 'Munteanu', 'Turcan', 'Rotaru', 'Cojocaru'];
const cities = ['Chisinau', 'Balti', 'Cahul', 'Orhei', 'Ungheni', 'Comrat'];
const products = [
  { name: 'Laptop', price: 15999.99 },
  { name: 'Mouse', price: 249.5 },
  { name: 'Keyboard', price: 799.0 },
  { name: 'Monitor', price: 4299.0 },
  { name: 'Headphones', price: 1199.9 },
  { name: 'USB Cable', price: 89.99 },
  { name: 'Webcam', price: 999.0 }
];
const statuses = ['Pending', 'Paid', 'Shipped', 'Cancelled'];
const DAY = 24 * 60 * 60 * 1000;

const users = [];
for (let i = 1; i <= 50; i++) {
  users.push({
    _id: new ObjectId(),
    name: `${firstNames[i % firstNames.length]} ${lastNames[i % lastNames.length]}`,
    email: `user${i}@example.com`,
    city: cities[i % cities.length],
    createdAt: new Date(Date.now() - i * DAY),
    version: NumberInt(0)
  });
}
appDb.users.insertMany(users);

const orders = [];
for (let i = 1; i <= 300; i++) {
  const user = users[(i * 7) % users.length];
  const product = products[i % products.length];
  const quantity = (i % 5) + 1;
  orders.push({
    _id: new ObjectId(),
    userId: user._id,
    product: product.name,
    quantity: NumberInt(quantity),
    unitPrice: NumberDecimal(product.price.toFixed(2)),
    total: NumberDecimal((product.price * quantity).toFixed(2)),
    status: statuses[i % statuses.length],
    createdAt: new Date(Date.now() - (i % 90) * DAY),
    version: NumberInt(0)
  });
}
appDb.orders.insertMany(orders);

print(`seeded ${users.length} users and ${orders.length} orders`);
