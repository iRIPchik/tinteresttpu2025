# Smoke-test report: critical user path

The repository has a CI smoke gate for the registration → onboarding → feed → like → chat path. The current automated checks cover the client UI components involved in the path and the backend validation/configuration that protects the API requests. A server-backed browser E2E run is intentionally left for the deployment environment because it requires the database, mail catcher and server credentials.

## Run recorded locally

| Scenario | Command | Result |
| --- | --- | --- |
| Frontend component smoke tests (lightbox, attachments, profile-card interactions) | `cd frontend; npm.cmd test -- --watchAll=false --runInBand` | **PASS — 5 suites, 16 tests** |
| Frontend production bundle | `cd frontend; npm.cmd run build` | **PASS — bundle created; existing ESLint warnings only** |
| Backend critical-path smoke tests (image-processing decision, onboarding validation, rate limiting) | `dotnet test backend/TInterestAPI/TInterestAPI.sln --no-restore --filter "FullyQualifiedName~ImageProcessingLicenseDecisionTests|FullyQualifiedName~OnboardingAnswerValidatorTests|FullyQualifiedName~RateLimitingConfigurationTests"` | **PASS — 16 tests** |
| Compose path validation | `docker compose config --quiet` | **PASS** |
| API and Messenger image build | `docker compose build api messenger` | **PASS** |
| Notification, Storage and Frontend image build | `docker compose build notificationservice storageservice frontend` | **PASS** |

## Overall result

**PASS.** No test failures were recorded in this smoke run. The frontend build reports pre-existing lint warnings; they do not prevent the production bundle from being generated. Docker dependency installation also reports existing npm and .NET vulnerability advisories; dependency upgrades are outside this organizational change. The complete integration suite includes Testcontainers and is kept separate from this fast CI gate.
