# API documentation

The backend exposes three HTTP services and a storage service. Swagger remains available at `/swagger` for each service; this file is the repository-friendly endpoint index.

## Authentication

Protected endpoints use `Authorization: Bearer <JWT>`. Internal service endpoints validate `X-Internal-Api-Key`. The access column is the controller default; individual actions decorated with `AllowAnonymous` or an internal-key check override it. JSON uses `application/json`; upload endpoints use `multipart/form-data`.

## TInterestAPI

| Method | Path | Controller | Access |
| --- | --- | --- | --- |
| `GET` | `/api/Account/auto-login/{linkId}` | `AccountController.AutoLogin` | public |
| `GET` | `/api/Account/confirm-email` | `AccountController.ConfirmEmail` | public |
| `POST` | `/api/Account/login` | `AccountController.Login` | public |
| `POST` | `/api/Account/register` | `AccountController.Register` | public |
| `POST` | `/api/Account/request-password-reset` | `AccountController.RequestPasswordReset` | public |
| `GET` | `/api/Account/reset-password` | `AccountController.ResetPasswordPage` | public |
| `POST` | `/api/Account/reset-password` | `AccountController.ResetPassword` | public |
| `POST` | `/api/Account/reset-password-form` | `AccountController.ResetPasswordForm` | public |
| `GET` | `/api/Likes` | `LikesController.GetLikes` | JWT |
| `GET` | `/api/Likes/blacklist` | `LikesController.GetBlacklist` | JWT |
| `POST` | `/api/Likes/blacklist/{userId}` | `LikesController.ToggleBlacklist` | JWT |
| `POST` | `/api/Likes/dislike/{userId}` | `LikesController.ToggleDislike` | JWT |
| `GET` | `/api/Likes/reaction/{userId}` | `LikesController.GetReaction` | JWT |
| `PUT` | `/api/Likes/reaction/{userId}` | `LikesController.SetReaction` | JWT |
| `GET` | `/api/Likes/disliked-by-me` | `LikesController.GetDislikedByMe` | JWT |
| `GET` | `/api/Likes/internal/blocks/exists` | `LikesController.IsBlockedInternal` | JWT |
| `POST` | `/api/Likes/like/{userId}` | `LikesController.ToggleLike` | JWT |
| `GET` | `/api/Likes/liked-by-me` | `LikesController.GetLikedByMe` | JWT |
| `GET` | `/api/Likes/likes-me` | `LikesController.GetLikesMe` | JWT |
| `GET` | `/api/Likes/mutual-likes` | `LikesController.GetMutualLikes` | JWT |
| `POST` | `/api/Likes/sync-conversations` | `LikesController.SyncConversations` | JWT |
| `GET` | `/api/Matching/batch` | `MatchingController.GetBatch` | JWT |
| `GET` | `/api/Matching/feed` | `MatchingController.GetFeedByClusters` | JWT |
| `GET` | `/api/Matching/history` | `MatchingController.GetHistory` | JWT |
| `POST` | `/api/Matching/recycle-viewed` | `MatchingController.RecycleViewed` | JWT |
| `POST` | `/api/Matching/viewed` | `MatchingController.MarkAsViewed` | JWT |
| `PUT` | `/api/Onboarding/answers/by-index` | `OnboardingController.UpsertAnswersByIndex` | JWT |
| `GET` | `/api/Onboarding/answers/{questionId:int}` | `OnboardingController.GetAnswerByQuestionId` | JWT |
| `GET` | `/api/Onboarding/questions/{index:int}` | `OnboardingController.GetQuestionByIndex` | JWT |
| `GET` | `/api/Onboarding/status` | `OnboardingController.GetStatus` | JWT |
| `GET` | `/api/Profile/avatars` | `ProfileController.GetAvatars` | JWT |
| `POST` | `/api/Profile/avatars` | `ProfileController.UploadAvatars` | JWT |
| `DELETE` | `/api/Profile/avatars/{avatarId:int}` | `ProfileController.DeleteAvatar` | JWT |
| `PUT` | `/api/Profile/avatars/{avatarId:int}/focus` | `ProfileController.SetAvatarFocus` | JWT |
| `PUT` | `/api/Profile/avatars/{avatarId:int}/primary` | `ProfileController.SetPrimaryAvatar` | JWT |
| `GET` | `/api/Profile/by-id/{id}` | `ProfileController.GetProfileById` | JWT |
| `GET` | `/api/Profile/cities` | `ProfileController.GetCitySuggestions` | JWT |
| `GET` | `/api/Profile/me` | `ProfileController.GetProfile` | JWT |
| `PUT` | `/api/Profile/me` | `ProfileController.UpdateProfile` | JWT |
| `GET` | `/api/Profile/{userId}/avatars` | `ProfileController.GetUserAvatars` | JWT |
| `POST` | `/api/TestUsers/create` | `TestUsersController.CreateTestUser` | service key |
| `DELETE` | `/api/TestUsers/delete` | `TestUsersController.DeleteUser` | service key |
| `GET` | `/api/media/avatar-thumb` | `MediaController.GetAvatarThumb` | public |

## MessengerService

| Method | Path | Controller | Access |
| --- | --- | --- | --- |
| `GET` | `/api/conversations` | `ConversationsController.GetMyConversations` | JWT |
| `POST` | `/api/conversations/direct/{otherUserId}/messages` | `MessagesController.SendDirectMessage` | JWT |
| `POST` | `/api/conversations/direct/{otherUserId}/messages/with-attachment` | `MessagesController.SendDirectMessageWithAttachment` | JWT |
| `GET` | `/api/conversations/{conversationId:guid}/messages` | `MessagesController.GetMessages` | JWT |
| `GET` | `/api/conversations/{conversationId:guid}/messages/operations/{operationId:guid}` | `MessagesController.FindSentMessage` | JWT |
| `POST` | `/api/conversations/{conversationId:guid}/messages` | `MessagesController.SendMessage` | JWT |
| `PUT` | `/api/conversations/{conversationId:guid}/messages/read` | `MessagesController.MarkMessagesAsRead` | JWT |
| `POST` | `/api/conversations/{conversationId:guid}/messages/with-attachment` | `MessagesController.SendMessageWithAttachment` | JWT |
| `POST` | `/api/conversations/{conversationId:guid}/messages/{messageId:guid}/attachments` | `MessagesController.AddAttachment` | JWT |
| `DELETE` | `/api/conversations/{id:guid}` | `ConversationsController.DeleteConversation` | JWT |
| `GET` | `/api/conversations/{id:guid}` | `ConversationsController.GetConversation` | JWT |
| `POST` | `/api/internal/conversations/create` | `InternalConversationsController.CreateConversation` | service key |
| `GET` | `/api/messages/search` | `MessagesController.SearchMessages` | JWT |

## NotificationService

| Method | Path | Controller | Access |
| --- | --- | --- | --- |
| `GET` | `/api/notifications` | `NotificationsController.GetNotifications` | JWT |
| `POST` | `/api/notifications` | `NotificationsController.CreateNotification` | JWT |
| `POST` | `/api/notifications/internal` | `NotificationsController.CreateNotificationInternal` | JWT |
| `POST` | `/api/notifications/read-all` | `NotificationsController.MarkAllRead` | JWT |
| `POST` | `/api/notifications/read-sympathies` | `NotificationsController.MarkSympathiesRead` | JWT |
| `POST` | `/api/notifications/{id:guid}/read` | `NotificationsController.MarkRead` | JWT |

## StorageService

| Method | Path | Controller | Access |
| --- | --- | --- | --- |
| `DELETE` | `/api/Storage/delete` | `StorageController.Delete` | service key |
| `GET` | `/api/Storage/inventory` | `StorageController.Inventory` | service key |
| `POST` | `/api/Storage/upload` | `StorageController.Upload` | service key |

## Operational endpoints

Each service also exposes `GET /health/live` (process liveness) and `GET /health/ready` (dependency readiness). SignalR hubs are `/hubs/chat` for MessengerService and `/hubs/notifications` for NotificationService.

## Local Swagger URLs

| Service | URL |
| --- | --- |
| TInterestAPI | http://localhost:7031/swagger |
| MessengerService | http://localhost:7032/swagger |
| NotificationService | http://localhost:7033/swagger |
| StorageService | http://localhost:7034/swagger |


### Confirming a message after a timeout

`POST /api/conversations/{conversationId}/messages` accepts `{ "text": "...", "clientOperationId": "<uuid>" }`. The operation ID is optional. For one sender, repeating the same operation, conversation and text returns the stored message without a second notification. Reusing the ID for another payload returns 409. `GET /api/conversations/{conversationId}/messages/operations/{operationId}` looks up the current sender's message. This contract applies to the text endpoint of an existing conversation.
