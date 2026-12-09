# One-shot job: initiates the replica set and seeds data (same script as locally).
# Build from the repository root: docker build -f deploy/mongo-init/Dockerfile .
FROM mongo:7
COPY mongo/init.js /scripts/init.js
ENTRYPOINT ["mongosh", "--nodb", "--quiet", "/scripts/init.js"]
