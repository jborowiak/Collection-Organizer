-- The extensions the app needs (docs/02-architecture.md §8.1); step 9 created the same ones in Neon.
CREATE EXTENSION IF NOT EXISTS vector;
CREATE EXTENSION IF NOT EXISTS pg_trgm;
CREATE EXTENSION IF NOT EXISTS unaccent;
