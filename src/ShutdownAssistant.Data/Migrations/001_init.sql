CREATE TABLE IF NOT EXISTS device (
  device_id TEXT PRIMARY KEY,
  display_name TEXT NOT NULL,
  simulation INTEGER NOT NULL DEFAULT 1,
  access_kind INTEGER NOT NULL DEFAULT 0,
  time_zone TEXT NOT NULL,
  shared_protection INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS member (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  subject_id TEXT NOT NULL UNIQUE,
  role INTEGER NOT NULL,
  totp_secret_protected BLOB,
  expires_at TEXT
);

CREATE TABLE IF NOT EXISTS plan (
  task_code TEXT PRIMARY KEY,
  status INTEGER NOT NULL,
  mode INTEGER NOT NULL,
  execute_at TEXT,
  simulation INTEGER NOT NULL,
  source TEXT NOT NULL,
  operator_id TEXT,
  cancel_code TEXT,
  created_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS message_dedup (
  message_key TEXT PRIMARY KEY,
  seen_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS audit_log (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  at TEXT NOT NULL,
  action TEXT NOT NULL,
  detail TEXT NOT NULL
);
