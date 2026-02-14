-- Fix Onboarding
UPDATE "AspNetUsers" 
SET "IsOnboardingCompleted" = true 
WHERE "Email" LIKE 'seed_%' OR "Email" LIKE 'testuser%';

-- Ensure Cluster 1 exists
INSERT INTO "Clusters" ("Id", "Code", "Name", "Family")
VALUES (1, 'C01', 'Tech Enthusiasts', 'Values')
ON CONFLICT ("Id") DO NOTHING;

-- Link users to clusters
INSERT INTO "UserClusters" ("UserId", "ClusterId", "Score", "IsPrimary", "UpdatedAt")
SELECT "Id", 1, 0.9, true, NOW()
FROM "AspNetUsers"
WHERE ("Email" LIKE 'seed_%' OR "Email" LIKE 'testuser%')
  AND NOT EXISTS (SELECT 1 FROM "UserClusters" uc WHERE uc."UserId" = "AspNetUsers"."Id" AND uc."ClusterId" = 1);

-- Verify
SELECT count(*) as "Users seeded with clusters" FROM "UserClusters";
