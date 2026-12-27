namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// The tables of an Actual Budget file as they were in 2021. Actual brings an older file up to date when it opens it,
/// so this works in every version since, where a newer one wouldn't open in an older Actual.
/// </summary>
internal static class ActualSchema
{
    /// <summary>
    /// The changes Actual had made to its tables by then, which it goes on from.
    /// </summary>
    public static readonly long[] Migrations =
    [
        1548957970627, 1550601598648, 1555786194328, 1561751833510, 1567699552727, 1582384163573, 1597756566448,
        1608652596043, 1608652596044, 1612625548236, 1614782639336, 1615745967948, 1616167010796, 1618975177358,
        1632571489012
    ];

    /// <summary>
    /// Makes the tables.
    /// </summary>
    public const string Create = """
        CREATE TABLE __migrations__ (id INT PRIMARY KEY NOT NULL);
        CREATE TABLE __meta__ (key TEXT PRIMARY KEY, value TEXT);
        CREATE TABLE created_budgets (month TEXT PRIMARY KEY);
        CREATE TABLE banks (id TEXT PRIMARY KEY, bank_id TEXT, name TEXT, tombstone INTEGER DEFAULT 0);
        CREATE TABLE accounts (id TEXT PRIMARY KEY, account_id TEXT, name TEXT, balance_current INTEGER,
            balance_available INTEGER, balance_limit INTEGER, mask TEXT, official_name TEXT, type TEXT, subtype TEXT,
            bank TEXT, offbudget INTEGER DEFAULT 0, closed INTEGER DEFAULT 0, tombstone INTEGER DEFAULT 0,
            sort_order REAL);
        CREATE TABLE pending_transactions (id TEXT PRIMARY KEY, acct INTEGER, amount INTEGER, description TEXT,
            date TEXT, FOREIGN KEY(acct) REFERENCES accounts(id));
        CREATE TABLE category_groups (id TEXT PRIMARY KEY, name TEXT, is_income INTEGER DEFAULT 0, sort_order REAL,
            tombstone INTEGER DEFAULT 0);
        CREATE TABLE categories (id TEXT PRIMARY KEY, name TEXT, is_income INTEGER DEFAULT 0, cat_group TEXT,
            sort_order REAL, tombstone INTEGER DEFAULT 0);
        CREATE TABLE category_mapping (id TEXT PRIMARY KEY, transferId TEXT);
        CREATE TABLE payees (id TEXT PRIMARY KEY, name TEXT, category TEXT, tombstone INTEGER DEFAULT 0,
            transfer_acct TEXT);
        CREATE TABLE payee_rules (id TEXT PRIMARY KEY, payee_id TEXT, type TEXT, value TEXT,
            tombstone INTEGER DEFAULT 0);
        CREATE INDEX payee_rules_lowercase_index ON payee_rules(LOWER(value));
        CREATE TABLE payee_mapping (id TEXT PRIMARY KEY, targetId TEXT);
        CREATE TABLE transactions (id TEXT PRIMARY KEY, isParent INTEGER DEFAULT 0, isChild INTEGER DEFAULT 0,
            acct TEXT, category TEXT, amount INTEGER, description TEXT, notes TEXT, date INTEGER, financial_id TEXT,
            type TEXT, location TEXT, error TEXT, imported_description TEXT, starting_balance_flag INTEGER DEFAULT 0,
            transferred_id TEXT, sort_order REAL, tombstone INTEGER DEFAULT 0, cleared INTEGER DEFAULT 1,
            pending INTEGER DEFAULT 0, parent_id TEXT, schedule TEXT);
        CREATE INDEX trans_category_date ON transactions(category, date);
        CREATE INDEX trans_category ON transactions(category);
        CREATE INDEX trans_date ON transactions(date);
        CREATE INDEX trans_parent_id ON transactions(parent_id);
        CREATE INDEX trans_sorted ON transactions(date desc, starting_balance_flag, sort_order desc, id);
        CREATE TABLE rules (id TEXT PRIMARY KEY, stage TEXT, conditions TEXT, actions TEXT,
            tombstone INTEGER DEFAULT 0);
        CREATE TABLE schedules (id TEXT PRIMARY KEY, rule TEXT, active INTEGER DEFAULT 0,
            completed INTEGER DEFAULT 0, posts_transaction INTEGER DEFAULT 0, tombstone INTEGER DEFAULT 0);
        CREATE TABLE schedules_next_date (id TEXT PRIMARY KEY, schedule_id TEXT, local_next_date INTEGER,
            local_next_date_ts INTEGER, base_next_date INTEGER, base_next_date_ts INTEGER);
        CREATE TABLE schedules_json_paths (schedule_id TEXT PRIMARY KEY, payee TEXT, account TEXT, amount TEXT,
            date TEXT);
        CREATE TABLE zero_budget_months (id TEXT PRIMARY KEY, buffered INTEGER DEFAULT 0);
        CREATE TABLE zero_budgets (id TEXT PRIMARY KEY, month INTEGER, category TEXT, amount INTEGER DEFAULT 0,
            carryover INTEGER DEFAULT 0);
        CREATE TABLE reflect_budgets (id TEXT PRIMARY KEY, month INTEGER, category TEXT, amount INTEGER DEFAULT 0,
            carryover INTEGER DEFAULT 0);
        CREATE TABLE notes (id TEXT PRIMARY KEY, note TEXT);
        CREATE TABLE kvcache (key TEXT PRIMARY KEY, value TEXT);
        CREATE TABLE kvcache_key (id INTEGER PRIMARY KEY, key REAL);
        CREATE TABLE messages_crdt (id INTEGER PRIMARY KEY, timestamp TEXT NOT NULL UNIQUE, dataset TEXT NOT NULL,
            row TEXT NOT NULL, column TEXT NOT NULL, value BLOB NOT NULL);
        CREATE INDEX messages_crdt_search ON messages_crdt(dataset, row, column, timestamp);
        CREATE TABLE messages_clock (id INTEGER PRIMARY KEY, clock TEXT);
        """;
}
