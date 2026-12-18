# Astrolabe (Story Weaver's 3D sky)

- `astrolabe.src.js` — the source (three.js r170, ES modules).
- `astrolabe.bundle.js` — what Atlas ships (embedded in Atlas.exe, extracted to `%LOCALAPPDATA%\Atlas\astrolabe\<version>`).
- `index.html` — the page (its look comes from Atlas's theme, sent with the data).

Rebuild after changing the source (any machine with Node):

```
npm i three@0.170.0 esbuild@0.24.0
npx esbuild astrolabe.src.js --bundle --minify --format=iife --target=chrome110 --outfile=astrolabe.bundle.js
```
