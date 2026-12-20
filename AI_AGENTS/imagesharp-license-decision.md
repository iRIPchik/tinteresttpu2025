# Image processing production decision

## Decision

The backend uses `SkiaSharp` `4.155.0` and
`SkiaSharp.NativeAssets.Linux.NoDependencies` `4.155.0` for avatar
identification, EXIF orientation, resizing, focal-point cropping and WebP/JPEG
encoding.

Both packages are MIT licensed and do not require a commercial runtime license.
The Linux native-assets package is included explicitly because the production
containers run on Linux and must carry the Skia native library.

`SixLabors.ImageSharp` was removed from the backend and test projects. This
avoids the Release-build license gate that blocked the previous
`ImageSharp 4.1.3` path.

## Compatibility contract

- Upload validation still accepts JPEG, PNG, GIF and WebP inputs.
- Non-WebP avatar uploads are decoded, orientation-corrected and encoded as
  WebP with the existing maximum dimension and quality limits.
- Existing WebP uploads keep the existing fast path after dimension
  validation.
- Avatar thumbnails keep `contain` and focal-point-aware `cover` behavior and
  are written through an atomic temporary-file move.
- Skia bitmap, codec, canvas and encoded-data handles are disposed at the
  operation boundary.

## Verification

The decision is accepted only when all of the following pass:

```powershell
dotnet build backend/TInterestAPI/TInterestAPI.sln --no-restore
dotnet test backend/TInterestAPI/TInterestAPI.sln --no-restore
dotnet list backend/TInterestAPI/TInterestAPI.sln package --vulnerable --include-transitive
.\_unclassified\tools\backend-controlled-checks.ps1 -Run -RunDotnetChecks
.\_unclassified\tools\backend-runtime-checks.ps1 -Run -MatchingRequests 20
.\_unclassified\tools\verify-backend-static.ps1
```

The dependency audit must report no vulnerable packages in any backend
project. Release builds should use the normal container build after this
decision; no Six Labors license secret is required.


