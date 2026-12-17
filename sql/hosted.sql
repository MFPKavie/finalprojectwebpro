-- Pass It On tables and starting data for a hosted MySQL database that already exists
-- (MonsterASP.NET gives you one named dbXXXX). Open that database, then run this whole file.
-- Running it again deletes every table and starts over.
-- Made from schema.sql + seed.sql, minus the lines that make and select the passiton database.
SET NAMES utf8mb4;
SET FOREIGN_KEY_CHECKS = 0;
DROP TABLE IF EXISTS reports, reviews, wishlist, offers, photo_files, listing_photos, listings, categories, users;
SET FOREIGN_KEY_CHECKS = 1;

CREATE TABLE users (
    id            INT AUTO_INCREMENT PRIMARY KEY,
    name          VARCHAR(80)  NOT NULL,
    email         VARCHAR(120) NOT NULL UNIQUE,
    password_hash VARCHAR(120) NOT NULL,
    faculty       VARCHAR(80),
    line_id       VARCHAR(40),
    avatar        VARCHAR(80),
    role          ENUM('student','admin') NOT NULL DEFAULT 'student',
    created_at    DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
) DEFAULT CHARSET = utf8mb4;

CREATE TABLE categories (
    id   INT AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(50) NOT NULL UNIQUE,
    slug VARCHAR(50) NOT NULL UNIQUE
) DEFAULT CHARSET = utf8mb4;

CREATE TABLE listings (
    id             INT AUTO_INCREMENT PRIMARY KEY,
    seller_id      INT NOT NULL,
    category_id    INT NOT NULL,
    title          VARCHAR(100) NOT NULL,
    description    TEXT NOT NULL,
    price          INT NOT NULL CHECK (price BETWEEN 0 AND 20000000),
    item_condition ENUM('new','like_new','good','fair') NOT NULL,
    status         ENUM('available','reserved','sold') NOT NULL DEFAULT 'available',
    meetup_spot    VARCHAR(100),
    created_at     DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at     DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT fk_listing_seller   FOREIGN KEY (seller_id)   REFERENCES users(id),
    -- RESTRICT: a category that still has listings cannot be deleted (rule 8)
    CONSTRAINT fk_listing_category FOREIGN KEY (category_id) REFERENCES categories(id) ON DELETE RESTRICT,
    INDEX idx_listing_status_created (status, created_at)
) DEFAULT CHARSET = utf8mb4;

CREATE TABLE listing_photos (
    id         INT AUTO_INCREMENT PRIMARY KEY,
    listing_id INT NOT NULL,
    file_name  VARCHAR(80) NOT NULL,
    sort_order TINYINT NOT NULL DEFAULT 0,
    CONSTRAINT fk_photo_listing FOREIGN KEY (listing_id) REFERENCES listings(id) ON DELETE CASCADE
) DEFAULT CHARSET = utf8mb4;

-- the bytes of every uploaded image (listing photos and avatars), keyed by its random file name
CREATE TABLE photo_files (
    file_name VARCHAR(80) PRIMARY KEY,
    data      MEDIUMBLOB NOT NULL
) DEFAULT CHARSET = utf8mb4;

CREATE TABLE offers (
    id         INT AUTO_INCREMENT PRIMARY KEY,
    listing_id INT NOT NULL,
    buyer_id   INT NOT NULL,
    amount     INT NOT NULL CHECK (amount > 0),
    message    VARCHAR(300),
    status     ENUM('pending','accepted','declined','withdrawn') NOT NULL DEFAULT 'pending',
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_offer_listing FOREIGN KEY (listing_id) REFERENCES listings(id) ON DELETE CASCADE,
    CONSTRAINT fk_offer_buyer   FOREIGN KEY (buyer_id)   REFERENCES users(id)
) DEFAULT CHARSET = utf8mb4;

CREATE TABLE wishlist (
    user_id    INT NOT NULL,
    listing_id INT NOT NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (user_id, listing_id),
    CONSTRAINT fk_wish_user    FOREIGN KEY (user_id)    REFERENCES users(id),
    CONSTRAINT fk_wish_listing FOREIGN KEY (listing_id) REFERENCES listings(id) ON DELETE CASCADE
) DEFAULT CHARSET = utf8mb4;

CREATE TABLE reviews (
    id          INT AUTO_INCREMENT PRIMARY KEY,
    listing_id  INT NOT NULL,
    reviewer_id INT NOT NULL,
    rating      TINYINT NOT NULL CHECK (rating BETWEEN 1 AND 5),
    comment     VARCHAR(500),
    created_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uq_review_once (listing_id, reviewer_id),
    -- RESTRICT: a reviewed sale cannot be deleted (rule 7)
    CONSTRAINT fk_review_listing  FOREIGN KEY (listing_id)  REFERENCES listings(id) ON DELETE RESTRICT,
    CONSTRAINT fk_review_reviewer FOREIGN KEY (reviewer_id) REFERENCES users(id)
) DEFAULT CHARSET = utf8mb4;

CREATE TABLE reports (
    id          INT AUTO_INCREMENT PRIMARY KEY,
    listing_id  INT NOT NULL,
    reporter_id INT NOT NULL,
    reason      VARCHAR(300) NOT NULL,
    status      ENUM('open','dismissed') NOT NULL DEFAULT 'open',
    created_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_report_listing  FOREIGN KEY (listing_id)  REFERENCES listings(id) ON DELETE CASCADE,
    CONSTRAINT fk_report_reporter FOREIGN KEY (reporter_id) REFERENCES users(id)
) DEFAULT CHARSET = utf8mb4;


-- admin login: kavie@admin.com / Demo1234!  Change it before anyone else can reach the site.
INSERT INTO users (name, email, password_hash, faculty, line_id, role) VALUES
('Admin', 'kavie@admin.com', 'pbkdf2_sha256$600000$EHcH+yD5P9aiQO2PxXWsiw==$SEgvg8WgzMLOBTkBaveiNjpsNwtMYWh1V3Z8/jwa4Io=', NULL, NULL, 'admin');

INSERT INTO categories (name, slug) VALUES
('Textbooks', 'textbooks'), ('Electronics', 'electronics'), ('Dorm & Home', 'dorm-home'),
('Clothing & Uniforms', 'clothing'), ('Sports & Bikes', 'sports'), ('Other', 'other');
