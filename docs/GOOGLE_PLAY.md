# Google Play

`.github/workflows/play.yml` runs for every published release. It builds the Android bundle, waits for the owner's approval, signs the bundle and puts it on the **internal testing** track. Nothing reaches production from here: the owner promotes a release in Play Console.

- **build** runs Gradle with no key and no access to Google Play.
- **internal-testing** uses the GitHub environment `play`, which holds the key and starts only from an approved release tag. It signs (`android/play/sign.sh`), keeps the signed bundle on the run for 90 days, and uploads it (`android/play/upload.sh`). It signs in to Google with the identity of the run, so there is no Google key to store.

The repository is public, so anyone signed in to GitHub can download the bundles of a run. They hold what the app on Google Play holds.

## Set it up

1. **First bundle**: upload one by hand in Play Console, under Internal testing. Google's API works only for an app that has one.
2. **Google Cloud**, in the project of your choice: enable the two APIs, then make a service account that only this repository's `play` environment can use. `895474039` is the ID of `ZafTec/mizan`.

   ```sh
   PROJECT=your-project-id
   NUMBER=$(gcloud projects describe "$PROJECT" --format='value(projectNumber)')
   gcloud services enable androidpublisher.googleapis.com iamcredentials.googleapis.com --project="$PROJECT"
   gcloud iam service-accounts create play-upload --project="$PROJECT"
   gcloud iam workload-identity-pools create github --location=global --project="$PROJECT"
   gcloud iam workload-identity-pools providers create-oidc mizan-play --location=global --project="$PROJECT" \
     --workload-identity-pool=github --issuer-uri=https://token.actions.githubusercontent.com \
     --attribute-mapping='google.subject=assertion.sub,attribute.repository_id=assertion.repository_id' \
     --attribute-condition="assertion.repository_id == '895474039' && assertion.environment == 'play'"
   gcloud iam service-accounts add-iam-policy-binding "play-upload@$PROJECT.iam.gserviceaccount.com" --project="$PROJECT" \
     --role=roles/iam.workloadIdentityUser \
     --member="principalSet://iam.googleapis.com/projects/$NUMBER/locations/global/workloadIdentityPools/github/attribute.repository_id/895474039"
   echo "projects/$NUMBER/locations/global/workloadIdentityPools/github/providers/mizan-play"
   ```

3. **Play Console**, Users and permissions: invite the service account's address, for the Mizan app only, with **Release apps to testing tracks** and nothing else.
4. **GitHub**, Settings, Environments: create `play` with yourself as required reviewer, and under deployment branches and tags allow only the tag rule `v*`. Do this before you add the values. Leave **Prevent self-review** off, or you cannot approve a run that you started.
5. Add the values to that environment, not to the repository:

   | Kind | Name | Value |
   | --- | --- | --- |
   | Secret | `MIZAN_KEYSTORE_BASE64` | the keystore file in base64 |
   | Secret | `MIZAN_KEYSTORE_PASSWORD` | its password, which is also the key's |
   | Variable | `MIZAN_KEY_ALIAS` | the name of the key |
   | Variable | `PLAY_WORKLOAD_IDENTITY_PROVIDER` | the last line that step 2 prints |
   | Variable | `PLAY_SERVICE_ACCOUNT` | `play-upload@your-project-id.iam.gserviceaccount.com` |
   | Variable | `PLAY_RELEASE_STATUS` | optional: `draft` while Google refuses `completed` for an app that is still a draft |

   The build also reads the repository variables `MIZAN_FIREBASE_*`.

## When it fails

- Before the upload ends, nothing changes on Google Play. Fix the cause and choose **Re-run failed jobs**.
- "Version code … has already been used": this version is on Google Play already. The code comes from `version.txt`, so the next release has a new one.
- For a release whose run is gone, start the workflow by hand and choose the release's tag.
