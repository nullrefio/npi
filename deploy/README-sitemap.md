# Sitemap routing (plan W9.2)

The site and the API sit behind the shared nginx of another repository, which proxies only `/api/` to the `np-api` container. A crawler asks for
`/sitemap.xml` and `/sitemap-{section}-{page}.xml` at the **root** of the host, so those paths need their own location there. This repository cannot
change that nginx; add this to the `npidata.cc` server block:

```nginx
location ~ ^/sitemap(-[a-z]+-[0-9]+)?\.xml$ {
    proxy_pass http://np-api:8080;
    proxy_set_header Host $host;
    proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
    proxy_set_header X-Forwarded-Proto $scheme;
}
```

Without it the single-page app answers those paths with `index.html` and the sitemap is not read.

- The host the file URLs use is `Site__BaseUrl` (`SITE_BASE_URL` in the `.env`, default `https://npidata.cc`).
- `public/robots.txt` already names `https://npidata.cc/sitemap.xml`.
- Check after deploy: `curl -s https://npidata.cc/sitemap.xml` shows XML with `sitemap-pages-1.xml` and friends, and `curl -sI https://npidata.cc/sitemap-providers-1.xml` answers `200` with `application/xml`.
- The provider files are the active providers, 50,000 to a file (about 190 files at the real size), generated on request with `Cache-Control: public, max-age=3600`.
- Submit the index in Google Search Console and Bing Webmaster Tools. The plan's 8-week indexing measurement (W9.3) is read from those tools by hand.
