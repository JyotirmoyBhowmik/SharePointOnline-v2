-- Enterprise SharePoint GRC Platform - Database Setup
-- Run this script as PostgreSQL superuser

-- Create database
CREATE DATABASE grc_production;

\c grc_production;

-- Enable required extensions
CREATE EXTENSION IF NOT EXISTS ltree;  -- For hierarchical paths
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";  -- For UUID generation

-- Create schemas
CREATE SCHEMA inventory;
CREATE SCHEMA rbac;
CREATE SCHEMA audit;
CREATE SCHEMA jobs;

-- Create application role
CREATE ROLE grc_app WITH LOGIN PASSWORD 'CHANGE_ME_IN_PRODUCTION';

-- Grant permissions
GRANT CONNECT ON DATABASE grc_production TO grc_app;
GRANT USAGE ON SCHEMA inventory, rbac, audit, jobs TO grc_app;
GRANT ALL PRIVILEGES ON ALL TABLES IN SCHEMA inventory, rbac, audit, jobs TO grc_app;
GRANT ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA inventory, rbac, audit, jobs TO grc_app;

-- Future tables auto-grant
ALTER DEFAULT PRIVILEGES IN SCHEMA inventory GRANT ALL ON TABLES TO grc_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA rbac GRANT ALL ON TABLES TO grc_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA audit GRANT ALL ON TABLES TO grc_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA jobs GRANT ALL ON TABLES TO grc_app;

-- Performance tuning for Windows Server (16GB RAM server)
ALTER SYSTEM SET shared_buffers = '4GB';
ALTER SYSTEM SET effective_cache_size = '12GB';
ALTER SYSTEM SET maintenance_work_mem = '1GB';
ALTER SYSTEM SET checkpoint_completion_target = 0.9;
ALTER SYSTEM SET wal_buffers = '16MB';
ALTER SYSTEM SET default_statistics_target = 100;
ALTER SYSTEM SET random_page_cost = 1.1;  -- SSD storage
ALTER SYSTEM SET effective_io_concurrency = 200;
ALTER SYSTEM SET work_mem = '32MB';
ALTER SYSTEM SET min_wal_size = '1GB';
ALTER SYSTEM SET max_wal_size = '4GB';
ALTER SYSTEM SET max_worker_processes = 8;
ALTER SYSTEM SET max_parallel_workers_per_gather = 4;
ALTER SYSTEM SET max_parallel_workers = 8;

-- Reload configuration
SELECT pg_reload_conf();

-- Display confirmation
SELECT 'Database setup complete. Connection string: Host=localhost;Port=5432;Database=grc_production;Username=grc_app;Password=CHANGE_ME' AS connection_info;
