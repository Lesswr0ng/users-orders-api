#!/usr/bin/env bash
# One-time creation of everything in Azure. Run it in Azure Cloud Shell (Bash):
#   git clone https://github.com/Lesswr0ng/users-orders-api && bash users-orders-api/deploy/azure/setup.sh
# Before running: the CI pipeline has pushed the images once, and the 4 packages on GitHub are Public.
#
# Result (all separate container apps in one environment):
#   gateway (public HTTPS) -> api1 | api2 | api3 (internal HTTP) -> redis + mongo1/2/3 (internal TCP)
#   mongo-init: job that initiates replica set rs0 and seeds data
set -euo pipefail

RG=users-orders-rg
LOCATION=${LOCATION:-westeurope}          # override: LOCATION=northeurope bash setup.sh
ENV_NAME=users-orders-env
VNET=users-orders-vnet
IMAGES=ghcr.io/lesswr0ng/users-orders-api

MONGO_CS="mongodb://mongo1:27017,mongo2:27017,mongo3:27017/?replicaSet=rs0&w=majority"
REDIS_CS="redis:6379,abortConnect=false"

echo "==> Providers and CLI extension"
az extension add --name containerapp --upgrade --yes
az provider register --namespace Microsoft.App --wait
az provider register --namespace Microsoft.OperationalInsights --wait

echo "==> Resource group"
az group create -n $RG -l $LOCATION -o none

echo "==> VNet + subnet for Container Apps (required for TCP ingress: MongoDB, Redis)"
az network vnet create -g $RG -n $VNET -l $LOCATION --address-prefixes 10.0.0.0/16 -o none
SUBNET_ID=$(az network vnet subnet create -g $RG --vnet-name $VNET -n aca \
  --address-prefixes 10.0.0.0/23 \
  --delegations Microsoft.App/environments \
  --query id -o tsv)

echo "==> Container Apps environment (takes a few minutes)"
az containerapp env create -g $RG -n $ENV_NAME -l $LOCATION \
  --infrastructure-subnet-resource-id "$SUBNET_ID" -o none

echo "==> MongoDB nodes mongo1..3 (internal TCP 27017)"
# Storage is the container's own disk: data is lost if a node restarts.
# A restarted node gets its data back from the others (initial sync).
for i in 1 2 3; do
  az containerapp create -g $RG -n mongo$i --environment $ENV_NAME \
    --image $IMAGES/mongo:latest \
    --ingress internal --transport tcp --target-port 27017 --exposed-port 27017 \
    --min-replicas 1 --max-replicas 1 --cpu 0.5 --memory 1.0Gi -o none
done

echo "==> Redis (internal TCP 6379)"
az containerapp create -g $RG -n redis --environment $ENV_NAME \
  --image redis:7-alpine \
  --ingress internal --transport tcp --target-port 6379 --exposed-port 6379 \
  --min-replicas 1 --max-replicas 1 --cpu 0.25 --memory 0.5Gi -o none

echo "==> mongo-init job: replica set + seed"
az containerapp job create -g $RG -n mongo-init --environment $ENV_NAME \
  --trigger-type Manual --replica-timeout 600 --replica-retry-limit 2 \
  --replica-completion-count 1 --parallelism 1 \
  --image $IMAGES/mongo-init:latest --cpu 0.25 --memory 0.5Gi -o none
az containerapp job start -g $RG -n mongo-init -o none

echo "==> API instances api1..3 (internal HTTP), each reading from its own Mongo node"
for i in 1 2 3; do
  az containerapp create -g $RG -n api$i --environment $ENV_NAME \
    --image $IMAGES/api:latest \
    --ingress internal --target-port 8080 \
    --min-replicas 1 --max-replicas 1 --cpu 0.25 --memory 0.5Gi \
    --env-vars "INSTANCE_NAME=api$i" "Mongo__ReadNodeTag=$i" \
               "Mongo__ConnectionString=$MONGO_CS" "Mongo__Database=usersorders" \
               "ConnectionStrings__Redis=$REDIS_CS" "Cache__TtlSeconds=60" -o none
done

echo "==> Gateway (public)"
az containerapp create -g $RG -n gateway --environment $ENV_NAME \
  --image $IMAGES/gateway:latest \
  --ingress external --target-port 80 \
  --min-replicas 1 --max-replicas 1 --cpu 0.25 --memory 0.5Gi -o none

URL=$(az containerapp show -g $RG -n gateway --query properties.configuration.ingress.fqdn -o tsv)
echo
echo "Done. API: https://$URL/api/users"
echo "Check the init job: az containerapp job execution list -g $RG -n mongo-init -o table"
echo
echo "For automatic deploys from GitHub, create the credentials and save the JSON as secret AZURE_CREDENTIALS:"
echo "  az ad sp create-for-rbac --name users-orders-github --role contributor \\"
echo "    --scopes /subscriptions/$(az account show --query id -o tsv)/resourceGroups/$RG --json-auth"
