# Sugar Bag Collection Organizer — Custom Domain Plan

| | |
|---|---|
| **Document** | Plan for serving the app at `sucrology.app` |
| **Version** | 1.1 (the domain is `sucrology.app`; 1.0 said `.com` by mistake) |
| **Related** | `02-architecture.md` (§8), `infra/README.md` |

---

## Goal

The app opens at **`https://sucrology.app`**. `www.sucrology.app` leads to the same place. The domain is registered at Cloudflare; the app stays on Azure.

## Decisions

| Decision | Reason |
|---|---|
| Main address is `sucrology.app`; `www` redirects to it | One address means one sign-in and one installed app |
| The **API keeps its Azure address** | Users never see it. A name such as `api.sucrology.app` needs a certificate and binding in Bicep, for no visible gain; it can be added later |
| Cloudflare provides **DNS only** (grey cloud), no proxy | Azure Static Web Apps already serves the files worldwide over HTTPS; the proxy can block Azure's domain check |
| The old `azurestaticapps.net` address stays allowed | The app keeps working during the change, and it is the way back |

**Cost:** only the yearly domain renewal. The Free plan of Static Web Apps allows 2 custom domains (`sucrology.app` and `www`) with certificates included.

## Status

| # | Step | Who | Done |
|---|---|---|---|
| D1 | Secure the domain | You | ☑ |
| D2 | Let the API accept the new address | Claude Code | ☑ |
| D3 | Deploy the infrastructure change (again: the domain is `.app`, not `.com`) | You | ☐ |
| D4 | Register the new sign-in addresses | You | ☐ |
| D5 | Connect `sucrology.app` and `www` | You | ☐ |
| D6 | Make `sucrology.app` the main address | You | ☐ |
| D7 | Test | You | ☐ |

Do the steps in this order: until D6, nothing changes for the old address.

**Best time:** before step 26 of the MVP plan, so that the phone app is installed from the final address.

---

## D1 — Secure the domain (You)

In the Cloudflare dashboard:

1. Turn on **two-factor authentication** for your account. Whoever controls the domain controls where your app's address leads.
2. Check that **auto-renew** is on for `sucrology.app` and the payment method is valid.

## D2 — Let the API accept the new address (Claude Code)

Ask: *"Implement step D2 of `docs/04-domain-plan.md`"*.

1. `infra/main.bicep` and `main.bicepparam`: a setting for the web app's own domain (`sucrology.app`); the API allows `https://sucrology.app` **in addition to** the Azure address (`Cors__AllowedOrigins__1`).
2. Update `infra/README.md`, `README.md` and the architecture document (§8, change log).
3. Check that the template compiles (`az bicep build`).

**Done when:** the template compiles, the documents are updated, and the change is committed.

## D3 — Deploy the infrastructure change (You)

A push to GitHub updates only the API image and the web files, **not** these settings.

1. Follow **"Deploy again, or change a secret"** in [`infra/README.md`](../infra/README.md). Both database strings are needed again, and keep the current API image as shown there.
2. In the what-if preview, check that the only intended change is the new allowed address.

**Done when:** the deployment succeeds and the old address still works.

## D4 — Register the new sign-in addresses (You)

In `entra.microsoft.com`, switched to the **external** tenant: *App registrations* → `SugarBags Web` → *Authentication* → add two **Single-page application** redirect URIs:

```
https://sucrology.app/authentication/login-callback
https://sucrology.app/authentication/logout-callback
```

Keep the existing ones. Google needs no change: it returns to Microsoft, not to your app.

**Done when:** both addresses are saved.

## D5 — Connect `sucrology.app` and `www` (You)

You work in two places: the Azure portal (`rg-sugarbags` → `sugarbags-web`) and Cloudflare (`sucrology.app` → **DNS** → **Records**). The app's Azure host name is shown as **URL** on its Overview page; use it **without** `https://`.

**Before you start:** delete any records Cloudflare already has for `@` or `www` that you do not need (MX and other mail records can stay).

**The main domain**

1. Azure: **Custom domains** → **+ Add** → *Custom domain on other DNS* → enter `sucrology.app` → record type **TXT** → **Generate code** → copy it.
2. Cloudflare: add a record: type **TXT**, name `@`, content: the code.
3. Cloudflare: add a record: type **CNAME**, name `@`, target: the Azure host name, proxy status **DNS only**. (A CNAME on the main domain works at Cloudflare through *CNAME flattening*.)
4. Wait until Azure shows the domain as **Ready**.

**The `www` name**

5. Cloudflare: add a record: type **CNAME**, name `www`, target: the Azure host name, **DNS only**.
6. Azure: **+ Add** → `www.sucrology.app` → record type **CNAME** → **Add**. Wait for **Ready**.

It often takes minutes, but can take up to 72 hours.

**Done when:** both domains are **Ready** in Azure, and `https://sucrology.app` shows the app with a valid certificate.

## D6 — Make `sucrology.app` the main address (You)

Azure: **Custom domains** → select `sucrology.app` → **Set default**. Requests to the other addresses are then redirected to it.

**Done when:** `https://www.sucrology.app` ends up on `https://sucrology.app`. Also note what the old Azure address does.

## D7 — Test (You)

1. Open `https://sucrology.app` in a private window → sign in with Google → your collection appears.
2. Add a test item with a photo, run a check, delete the item.
3. Open a page address directly, e.g. `https://sucrology.app/collection`.
4. **Sign out**, then sign in again.
5. Phone: remove the old installed app, open the new address in Chrome, **Install app**, and allow the camera again if asked.

**Done when:** everything works on desktop and phone. Tell Claude Code, so it can update the web address in its notes and documents.

---

## What changes for you

- You sign in once again: browsers keep sign-ins per address.
- An app installed from the old address has to be installed again.
- Your collection and photos are not affected: they stay in the same database and storage.

## If something goes wrong

| Problem | Likely cause and fix |
|---|---|
| Azure stays on *Validating* | The TXT or CNAME record differs from what Azure shows, or the proxy is on (orange cloud). Fix it and wait |
| Sign-in error mentioning a **redirect URI** | D4: the address must match exactly |
| The app loads, but "The server cannot be reached" | D2 or D3 is missing: the API does not allow the new address yet |
| You need to go back | Azure: **Unset default** on `sucrology.app`, then use the old address |

## Not included

- `api.sucrology.app` for the API.
- Your own domain on the sign-in page (Microsoft requires an extra paid service for it).
- E-mail addresses at `sucrology.app`.

## Sources

- [Apex domain with an external DNS provider](https://learn.microsoft.com/en-us/azure/static-web-apps/apex-domain-external)
- [Subdomain with an external DNS provider](https://learn.microsoft.com/en-us/azure/static-web-apps/custom-domain-external)
- [Default domain](https://learn.microsoft.com/en-us/azure/static-web-apps/custom-domain-default)
- [Static Web Apps plans](https://learn.microsoft.com/en-us/azure/static-web-apps/plans)
