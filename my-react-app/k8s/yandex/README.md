# Deploy to Yandex Cloud Managed Kubernetes

This folder contains an isolated deployment flow for Yandex Cloud.
It does not change your existing `k8s/tinterest.yaml` (Selectel setup).

## Files in this folder

- `tinterest.yc.template.yaml` - Kubernetes template for ALB Ingress and Yandex Container Registry.
- `render-manifest.ps1` - renders final YAML from template.
- `build-and-push-images.ps1` - builds and pushes all 4 images.
- `deploy-yc.ps1` - creates/updates secrets and applies rendered manifest.
- `app-secrets.example.env` - required secret keys and connection string format.

## 1) Infrastructure in Yandex Cloud (manual, account-specific)

Use the official tutorial:

- https://yandex.cloud/ru/docs/tutorials/container-infrastructure/new-kubernetes-project
- Domain section (legacy URL you sent): https://yandex.cloud/ru/docs/managed-kubernetes/tutorials/new-kubernetes-project#register-domain

Main steps that must be done in your cloud account:

1. Create cloud/folder, VPC, and 2+ subnets in different availability zones.
2. Create service accounts and grant required roles.
3. Create security groups for cluster nodes and ALB.
4. Create Managed Kubernetes cluster + node group.
5. Create Container Registry and note `registry_id`.
6. Install ALB Ingress controller in cluster.
7. Delegate your domain NS records to Yandex DNS.
8. Create DNS zone + A records.
9. Create TLS certificate in Certificate Manager and note `certificate_id`.

## 2) Connect local kubectl to the Yandex cluster

```powershell
yc managed-kubernetes cluster get-credentials --id <cluster_id> --external --force
kubectl get nodes
```

## 3) Install ALB Ingress controller (official method)

```powershell
helm repo add yc-alb https://yc-cloud.github.io/yc-alb-ingress-controller-chart/
helm repo update yc-alb
kubectl apply -f https://raw.githubusercontent.com/yandex-cloud/yc-alb-ingress-controller/main/deploy/yc-alb-ingress-controller-crds.yaml
kubectl create namespace yc-alb
kubectl create secret generic yc-alb-ingress-controller-sa-key `
  -n yc-alb `
  --from-file=saKey.json=<authorized-key.json>
helm install -n yc-alb yc-alb-ingress-controller yc-alb/yc-alb-ingress-controller `
  --set folderId=<folder-id> `
  --set clusterId=<cluster-id> `
  --set-file saKeySecretKey=saKey.json `
  --set logLevel=info
```

## 4) Build and push images

Login to registry first:

```powershell
yc iam create-token
docker login cr.yandex -u oauth -p <iam-token>
```

Build and push:

```powershell
.\k8s\yandex\build-and-push-images.ps1 -RegistryId <registry_id> -ImageTag 20260212-001
```

## 5) Prepare secrets and DB CA cert

```powershell
Copy-Item .\k8s\yandex\app-secrets.example.env .\k8s\yandex\app-secrets.env
```

Fill real values in `k8s/yandex/app-secrets.env`.

Download Yandex Managed PostgreSQL CA certificate and save it to:

- `k8s/yandex/root.crt`

## 6) Deploy

```powershell
$token = yc iam create-token

.\k8s\yandex\deploy-yc.ps1 `
  -RegistryId <registry_id> `
  -ImageTag 20260212-001 `
  -PrimaryHost t-interest.ru `
  -WwwHost www.t-interest.ru `
  -AlbGroup tinterest `
  -AlbSubnets "<subnet-id-1>,<subnet-id-2>" `
  -AlbSecurityGroups "<alb-security-group-id>" `
  -CertificateId <certificate_id> `
  -RegistryOauthToken $token
```

## 7) Verify

```powershell
kubectl get pods -n tinterest
kubectl get ingress -n tinterest
kubectl describe ingress tinterest -n tinterest
```

If ALB and DNS are configured correctly, app should open on:

- `https://t-interest.ru`
- `https://www.t-interest.ru`
