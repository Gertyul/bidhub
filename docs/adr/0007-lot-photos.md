# 0007. Lot photos

Date: 2026-12-29. Status: accepted.

## Storage and library

**Files live in a directory shared by Api and Worker.** In Docker this is the `lot-photos` volume. It needs no extra service or secret. The code uses `IPhotoStorage`, so the directory can be replaced with S3-compatible storage.

**NetVips processes images.** On ordinary 48-megapixel images in our Alpine image it needed 98–220 MB of memory, and SkiaSharp needed 300–440 MB. ImageSharp requires a license key for every build. NetVips is under the MIT license. Its native part, libvips, is under LGPL-3.0, which allows use as a separate unmodified library. The license texts are in `src/Modules/Catalog/licenses` and are copied into the images. Images are published for one platform, so they contain one native build.

## What is accepted and stored

- JPEG, PNG and still WebP. The type is taken from the first bytes, and every other libvips loader is blocked.
- Up to 20 MB, 50 megapixels and 12,000 pixels per side, at least 500 pixels per side. Dimensions are read from the header before decoding. Pixels are counted across all frames, and animated WebP is rejected.
- Every photo is decoded and encoded again as sRGB WebP without metadata, after applying the orientation. The original is not kept.
- The long edge is 320, 640, 1280 or 2560 pixels, never larger than the original.
- A lot has up to 10 photos in one ordered list. The first one is the main photo, so there is no separate flag that could disagree with the order.

**The server tells a cutout from an ordinary photo.** A photo with transparent edges is a cutout and stands on the stage as an object. Any other photo is shown as a panel. A normal map for the light can be added only by the demo seeder, sellers do not upload one.

## Limits on work

- One upload is one request with the file as its body. At most 16 bodies are received at the same time, 4 per seller, each for up to 3 minutes. After the first 10 seconds a body must arrive at 32 KB per second on average, otherwise a few very slow clients could hold every place. A body goes to a temporary file, so a slow client does not occupy a processing slot.
- Two photos are processed at the same time and 16 wait. When the queue is full, the response is 503 `server_busy`.
- Processing stops when the client disconnects or after one minute. libvips cannot be interrupted while it reads the scans of a progressive JPEG, so files with more than 32 scans are rejected before decoding. Ordinary ones have about 10.
- With less than 1 GB of free disk space, or after a failed write, the response is 503 `photo_storage_unavailable`. The lot does not change, and deleting still works.
- A seller can upload 100 photos per hour.

## Keeping files and MongoDB consistent

There is no transaction across the disk and MongoDB, so each photo has a record in `photo_files` with a state and a time of the next check.

| State | Meaning |
| --- | --- |
| `Uploading` | Files are being written |
| `Attaching` | All files are saved and the photo is being added to the lot |
| `Attached` | The photo is in the lot |
| `Deleting` | The files are being deleted |

**Upload:** create the record, write the files, move the record to `Attaching`, add the photo to the lot, move the record to `Attached`. A lot therefore never refers to a file that was not saved.

**Removal of a photo or a lot:** schedule a check, change the lot, move the record to `Deleting`, delete the files, delete the record.

**Worker repairs whatever was interrupted.** It takes records whose check is due, 10 minutes after the last step. An `Uploading` record is deleted. For `Attaching` and `Attached` the lot decides: the photo is confirmed if the lot has it and deleted otherwise. Worker never searches the disk for unknown files, so an empty or wrong database cannot cause mass deletion. The storage contains a `bidhub-photos` marker file. Without it nothing is deleted and the record is kept, so a Worker started without the volume reports errors instead of forgetting the files.

**Only one side can win.** `Uploading` changes to `Attaching` or to `Deleting` in one atomic update. An upload that lost deletes its files and returns 503 `upload_expired`.

**A stalled request cannot act later.** An upload could win, stall, and add the photo after Worker has deleted the files. Every change that adds or removes photos therefore carries a deadline, 10 seconds after its record was updated. MongoDB compares it with its own clock inside the same update and refuses a late one. Worker checks only minutes after the deadline, so clocks of different machines do not matter.

**Files from an expired upload are deleted twice,** the second time at the next check, in case the stalled request was still writing.

**Abandoned temporary files** are deleted by Worker after an hour.

## Access

**The public, the owner and the moderator use different addresses,** as with lots. Public photos require a status from `Lot.PublicStatuses`. The other two addresses require an access token, so a leaked link opens nothing. The website has to load such photos with `fetch`.

**Public photos are cached for a year, private ones are `private, no-store`.** A photo never changes under its address.

**Public photos can be used by any site.** They send `Access-Control-Allow-Origin: *` and `Cross-Origin-Resource-Policy: cross-origin`. The first header is always present: otherwise a browser could cache the response for an `<img>` and then refuse the same copy for WebGL.

## Consequences

- All instances of Api and Worker must run on one machine, or the storage has to be replaced.
- Back up the volume together with MongoDB.
- Photos are served from the API address. A separate domain is planned for the deployment and is set in `Catalog:Photos:PublicBaseUrl`.
- A reverse proxy must allow 20 MB bodies on the upload address.
- HEIC is not accepted.
- Memory use depends on the file. Interlaced 16-bit PNG and progressive CMYK JPEG are decoded whole and need about 500 MB each, so two at once take about 1 GB. The server needs that much spare memory, or `Catalog:Photos:MaximumPixels` or `MaximumProcessing` has to be lowered.
- Files are flushed to disk before the lot refers to them. New directories rely on the file system saving them together with the file, as ext4 and XFS do.
- A photo that was public may stay in caches for up to a year after the lot is hidden.
