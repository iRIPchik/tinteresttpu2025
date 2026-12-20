-- Fix Onboarding
UPDATE "AspNetUsers" 
SET "OnboardingCompleted" = true 
WHERE "Email" LIKE 'seed%' OR "Email" LIKE 'testuser%';

-- Ensure Cluster 1 exists
INSERT INTO "Clusters" ("Id", "Name", "Description", "Centroid", "CreatedAt")
VALUES (1, 'Tech Enthusiasts', 'People who love coding and design', '{0.1, 0.5, 0.9}', NOW())
ON CONFLICT ("Id") DO NOTHING;

-- Link users to clusters
INSERT INTO "UserClusters" ("UserId", "ClusterId", "Weight")
SELECT "Id", 1, 0.9
FROM "AspNetUsers"
WHERE ("Email" LIKE 'seed%' OR "Email" LIKE 'testuser%')
  AND NOT EXISTS (SELECT 1 FROM "UserClusters" uc WHERE uc."UserId" = "AspNetUsers"."Id" AND uc."ClusterId" = 1);

-- Ensure Onboarding Answers exist
INSERT INTO "OnboardingAnswers" ("UserId", "QuestionId", "AnswerValue", "Weight")
SELECT u."Id", 1, 'Coding', 1.0
FROM "AspNetUsers" u
WHERE (u."Email" LIKE 'seed%' OR u."Email" LIKE 'testuser%')
  AND NOT EXISTS (SELECT 1 FROM "OnboardingAnswers" oa WHERE oa."UserId" = u."Id" AND oa."QuestionId" = 1);

-- Verify
SELECT count(*) as "Users seeded with clusters" FROM "UserClusters";
