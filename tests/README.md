# Tests

`report-tests.sh` runs the 20 functional tests from the report (section 4.1) as real HTTP requests,
with cookies and anti-forgery tokens, against a running copy of the site. It needs Git Bash (or any
bash), `curl` and the `mysql` command-line client.

It creates three students (alice, bob, carol) and several listings, so always run it on a **separate,
fresh test database**, never on the real one.

## 1. Create the test database (once per run)

In MySQL as root, load the same two files as the real database, under another name, and let the app's
user into it:

```bash
sed 's/\bpassiton\b/passiton_test/g' sql/schema.sql | mysql -u root -p
sed 's/\bpassiton\b/passiton_test/g' sql/seed.sql   | mysql -u root -p
mysql -u root -p -e "GRANT SELECT, INSERT, UPDATE, DELETE ON passiton_test.* TO 'pio_app'@'localhost';"
```

## 2. Start the site on the test database

In a second terminal (`PIO_DB_PASSWORD` must be set, see the main README):

```bash
ConnectionStrings__PassItOn="Server=localhost;Port=3306;Database=passiton_test;User ID=pio_app" \
ASPNETCORE_URLS=http://localhost:5080 dotnet run --no-launch-profile
```

## 3. Run the tests

```bash
PIO_TEST_MYSQL="mysql -u root -pYOUR_ROOT_PASSWORD" bash tests/report-tests.sh
```

Each test prints `PASS` or `FAIL`, then a total; the script exits with 0 only when all 20 pass.
`PIO_TEST_URL` (default `http://localhost:5080`) and `PIO_TEST_DB` (default `passiton_test`) change
where it points. To run it again, repeat step 1 first: the script refuses a database that already
has its test students.

When you are done, remove the test database: `DROP DATABASE passiton_test;`
