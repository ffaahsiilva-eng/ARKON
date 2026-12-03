-- ARKON MMORPG - Etapa 01 PostgreSQL Schema
-- All 11 required entities with stable IDs, foreign keys, and transactional integrity.

CREATE TABLE IF NOT EXISTS accounts (
    account_id      UUID PRIMARY KEY,
    username        VARCHAR(64) NOT NULL UNIQUE,
    email           VARCHAR(160) NOT NULL UNIQUE,
    password_hash   TEXT NOT NULL, -- PBKDF2 / Argon2id hash (never plaintext)
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS characters (
    character_id    UUID PRIMARY KEY,
    account_id      UUID NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
    character_name  VARCHAR(48) NOT NULL UNIQUE,
    pos_x           REAL NOT NULL DEFAULT 0,
    pos_y           REAL NOT NULL DEFAULT 0,
    pos_z           REAL NOT NULL DEFAULT 0,
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS character_wallet (
    character_id    UUID PRIMARY KEY REFERENCES characters(character_id) ON DELETE CASCADE,
    beta_coin       BIGINT NOT NULL DEFAULT 0 CHECK (beta_coin >= 0),
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS character_inventory (
    inventory_row_id UUID PRIMARY KEY,
    character_id     UUID NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
    slot_index       INT NOT NULL CHECK (slot_index >= 0),
    item_id          VARCHAR(64) NOT NULL,
    quantity         INT NOT NULL CHECK (quantity > 0),
    UNIQUE (character_id, slot_index)
);

CREATE TABLE IF NOT EXISTS professions (
    profession_id          VARCHAR(48) PRIMARY KEY,
    display_name           VARCHAR(64) NOT NULL,
    future_specialization  VARCHAR(96) NOT NULL
);

CREATE TABLE IF NOT EXISTS profession_experience (
    character_id    UUID NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
    profession_id   VARCHAR(48) NOT NULL REFERENCES professions(profession_id) ON DELETE CASCADE,
    level           INT NOT NULL DEFAULT 1 CHECK (level >= 1),
    current_xp      INT NOT NULL DEFAULT 0 CHECK (current_xp >= 0),
    xp_to_next      INT NOT NULL DEFAULT 100 CHECK (xp_to_next > 0),
    PRIMARY KEY (character_id, profession_id)
);

CREATE TABLE IF NOT EXISTS npcs (
    npc_id              VARCHAR(64) PRIMARY KEY,
    npc_name            VARCHAR(64) NOT NULL,
    profession          VARCHAR(64) NOT NULL,
    establishment_type  VARCHAR(64) NOT NULL,
    trade_category      VARCHAR(64) NOT NULL,
    pos_x               REAL NOT NULL DEFAULT 0,
    pos_y               REAL NOT NULL DEFAULT 0,
    pos_z               REAL NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS npc_budgets (
    npc_id              VARCHAR(64) PRIMARY KEY REFERENCES npcs(npc_id) ON DELETE CASCADE,
    remaining_betacoin  BIGINT NOT NULL DEFAULT 25000 CHECK (remaining_betacoin >= 0),
    max_capacity        INT NOT NULL DEFAULT 1600,
    current_stored      INT NOT NULL DEFAULT 0 CHECK (current_stored >= 0),
    updated_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS npc_purchasing_rules (
    npc_id              VARCHAR(64) NOT NULL REFERENCES npcs(npc_id) ON DELETE CASCADE,
    item_id             VARCHAR(64) NOT NULL,
    unit_price_betacoin BIGINT NOT NULL CHECK (unit_price_betacoin > 0),
    max_buy_quantity    INT NOT NULL CHECK (max_buy_quantity > 0),
    current_bought      INT NOT NULL DEFAULT 0 CHECK (current_bought >= 0),
    PRIMARY KEY (npc_id, item_id)
);

CREATE TABLE IF NOT EXISTS transactions (
    transaction_id      UUID PRIMARY KEY,
    request_id          VARCHAR(64) NOT NULL UNIQUE, -- Idempotency key against duplicate requests
    character_id        UUID NOT NULL REFERENCES characters(character_id),
    npc_id              VARCHAR(64) NOT NULL REFERENCES npcs(npc_id),
    item_id             VARCHAR(64) NOT NULL,
    quantity            INT NOT NULL CHECK (quantity > 0),
    unit_price_betacoin BIGINT NOT NULL,
    total_betacoin      BIGINT NOT NULL,
    operation_type      VARCHAR(24) NOT NULL,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS resource_nodes (
    node_id             VARCHAR(64) PRIMARY KEY,
    node_kind           VARCHAR(32) NOT NULL,
    produced_item_id    VARCHAR(64) NOT NULL,
    available_quantity  INT NOT NULL DEFAULT 3 CHECK (available_quantity >= 0),
    max_quantity        INT NOT NULL DEFAULT 3 CHECK (max_quantity > 0),
    updated_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- Seed Gareth (First Buyer)
INSERT INTO npcs (npc_id, npc_name, profession, establishment_type, trade_category)
VALUES ('npc_gareth', 'Gareth', 'Comerciante', 'Mercado Geral', 'Recursos e Matérias-Primas')
ON CONFLICT (npc_id) DO NOTHING;

INSERT INTO npc_budgets (npc_id, remaining_betacoin, max_capacity, current_stored)
VALUES ('npc_gareth', 25000, 1600, 0)
ON CONFLICT (npc_id) DO NOTHING;

INSERT INTO npc_purchasing_rules (npc_id, item_id, unit_price_betacoin, max_buy_quantity) VALUES
    ('npc_gareth', 'wood', 12, 200),
    ('npc_gareth', 'iron_ore', 22, 200),
    ('npc_gareth', 'coal', 16, 200),
    ('npc_gareth', 'stone', 8, 200),
    ('npc_gareth', 'plant_fiber', 9, 200),
    ('npc_gareth', 'medicinal_herbs', 18, 200),
    ('npc_gareth', 'wheat', 10, 200),
    ('npc_gareth', 'fish', 15, 200)
ON CONFLICT (npc_id, item_id) DO NOTHING;
