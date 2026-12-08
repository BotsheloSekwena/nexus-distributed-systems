const path = require("path");
const dotenv = require("dotenv");
const { Pool } = require("pg");

dotenv.config({
    path: path.resolve(__dirname, "../../.env")
});

// A connection pool replaces broken connections automatically. A single
// long-lived Client cannot recover once PostgreSQL closes its connection.
const db = new Pool({
    host: process.env.POSTGRES_HOST,
    port: Number(process.env.POSTGRES_PORT),
    database: process.env.POSTGRES_DB,
    user: process.env.POSTGRES_USER,
    password: process.env.POSTGRES_PASSWORD,
    max: 10,
    idleTimeoutMillis: 30000,
    // Fail faster than the API's 3-second token-validation timeout.
    connectionTimeoutMillis: 2000
});

// Errors on idle connections (for example when PostgreSQL restarts) are
// emitted here. Without a listener, Node treats them as unhandled and exits.
db.on("error", (error) => {
    console.error(
        "PostgreSQL idle connection error:",
        error.code ?? "",
        error.message
    );
});

module.exports = db;