# Ideas

Mark a finished idea by changing `[ ]` to `[x]`.

## My

- [ ] Add a map
- [ ] Use exact location
- [ ] Fix login
- [ ] Different forms of display: gallery, list, details
- [ ] Add dark mode
- [x] Add Polish language version (`06-polish-language-plan.md`)
- [ ] Save the chosen language on the user's profile
- [x] Country should be selected from dropdown

## Before adding the real collection

- [ ] Photo backup (soft delete declined for now: keep the original photos elsewhere)
- [ ] Check the speed on the deployed app (limit: 3 s)
- [ ] Correct bag sometimes hidden under "Weak match"
- [ ] Bag with a photo can be hidden despite an exact name match


## Features

- [ ] Native Android app (Capacitor around the Angular app)
- [ ] "Copies owned" counter (spares for trading)
- [x] Browse by country (chosen from a list, can be not set)
- [ ] Filter by country, tags, from
- [ ] Search by photo on the collection page
- [ ] Attach the new photo to an existing bag after "duplicate"
- [ ] Soft delete: restore deleted bags
- [ ] Choose the photo side when saving after a check
- [ ] Read the text on the bag (OCR)
- [ ] Bulk upload, import and export
- [ ] iOS app (Capacitor)
- [x] Landing page for sucrology.app: about, contact, etc.
- [ ] Landing page: contact details, pricing answer in the FAQ
- [ ] Community, e.g. make a collection public (to be decided)
- [x] SEO: make the landing page easy to find in search engines
- [x] Register sucrology.app in Google Search Console and send the sitemap
- [ ] Add searching the sugar bag by photo - get the details of it, etc.

## Improvements

- [ ] Better corner detection
- [ ] Compare colours of look-alike bags
- [ ] Tune the match limits from real decisions
- [ ] Better feature matching for glossy or crumpled bags
- [ ] Send app errors and timings to Azure monitoring
- [x] Automated tests for the screens
- [ ] Run the screen tests in CI (needs the API, model and database there)
- [ ] Add logging to the backend
- [ ] Add proper tests

## Before inviting other users

- [ ] Close open sign-up in Entra
- [ ] Content Security Policy for the web app
- [ ] Publish the Google consent screen and allow the accounts
- [ ] Bigger database, more API instances, separate indexing worker
- [ ] Cookie policy, privacy policy, terms of use and other agreements
