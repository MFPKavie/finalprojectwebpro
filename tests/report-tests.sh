#!/usr/bin/env bash
# The 20 functional tests from the report (section 4.1), sent as real HTTP requests to a running copy of the site.
# Run it only against a fresh test database: it creates three students and several listings.
# How to set it up: tests/README.md.
#
#   PIO_TEST_URL    the running site                  (default http://localhost:5080)
#   PIO_TEST_MYSQL  a mysql client command, with login (default "mysql -u root")
#   PIO_TEST_DB     the test database                 (default passiton_test)
set -u
B="${PIO_TEST_URL:-http://localhost:5080}"
DB="${PIO_TEST_DB:-passiton_test}"
W="$(mktemp -d)"; trap 'rm -rf "$W"' EXIT
# Git Bash on Windows: curl.exe can't read /tmp/... paths, so give it the Windows form of the folder
command -v cygpath >/dev/null && W="$(cygpath -m "$W")"
J="$W/cookies"; mkdir -p "$J"
Q() { ${PIO_TEST_MYSQL:-mysql -u root} -N -B "$DB" -e "$1"; }
uid() { echo "(select id from users where email='$1@campus.ac.th')"; }
pass=0; fail=0
check() { if [ "$2" = 0 ]; then echo "PASS  $1"; pass=$((pass+1)); else echo "FAIL  $1   <-- $3"; fail=$((fail+1)); fi; }
tok() { curl -s -b "$J/$1" -c "$J/$1" "$B$2" | grep -o 'name="__RequestVerificationToken" type="hidden" value="[^"]*"' | head -1 | sed 's/.*value="//;s/"$//'; }
post() { local who=$1 url=$2; shift 2; curl -s -o /dev/null -w '%{http_code}' -b "$J/$who" -c "$J/$who" "$@" "$B$url"; }
page() { curl -s -b "$J/$1" "$B$2"; }
register() { local t; t=$(tok $1 /register); post $1 /register --data-urlencode "__RequestVerificationToken=$t" -d "Input.Name=${1^}&Input.Email=$1@campus.ac.th&Input.Password=secret123" >/dev/null; }
login() { local t; t=$(tok $1 /login); post $1 /login --data-urlencode "__RequestVerificationToken=$t" -d "Email=$1@campus.ac.th&Password=secret123"; }
newlisting() { # who title price category photos...
  local who=$1 title=$2 price=$3 cat=$4; shift 4; local t f=(); t=$(tok $who /listing/new)
  for p in "$@"; do f+=(-F "photos=@$p;type=image/png"); done
  curl -s -o /dev/null -w '%{redirect_url}' -b "$J/$who" -c "$J/$who" -F "__RequestVerificationToken=$t" \
    --form-string "Input.Title=$title" -F "Input.Description=Used for one semester, works fine." -F "Input.Price=$price" \
    -F "Input.ItemCondition=good" -F "Input.CategoryId=$cat" "${f[@]}" $B/listing/new | sed 's/.*id=//'; }
offer() { local t; t=$(tok $1 "/listing?id=$2"); post $1 "/listing?id=$2&handler=Offer" --data-urlencode "__RequestVerificationToken=$t" -d "Offer.Amount=$3"; }

# test files: the server only trusts the first bytes, so a PNG signature plus filler counts as a photo
PNG="$W/photo.png"; { printf '\x89PNG\r\n\x1a\n'; echo "test photo bytes"; } > "$PNG"
FAKE="$W/notes.jpg"; echo "plain text, not an image" > "$FAKE"
BIG="$W/big.png"; { printf '\x89PNG\r\n\x1a\n'; head -c 5242880 /dev/zero; } > "$BIG"
curl -s -o /dev/null --max-time 5 "$B/" || { echo "The site is not answering at $B. Start it first (tests/README.md)."; exit 2; }
[ "$(Q "select count(*) from users where email='alice@campus.ac.th'")" = 0 ] || { echo "$DB already has the test students. Load sql/schema.sql and sql/seed.sql into it again first."; exit 2; }

# 1
register alice; c=$(login alice); check "1  register, then log in" $([ "$c" = 302 ] && [ "$(Q "select count(*) from users where email='alice@campus.ac.th'")" = 1 ]; echo $?) "$c"
register bob; login bob >/dev/null; register carol; login carol >/dev/null
# 2
t=$(tok x /login); a=$(curl -s -b $J/x -c $J/x --data-urlencode "__RequestVerificationToken=$t" -d "Email=alice@campus.ac.th&Password=wrongpass" $B/login | grep -o 'Email or password is incorrect.')
t=$(tok x /login); b=$(curl -s -b $J/x -c $J/x --data-urlencode "__RequestVerificationToken=$t" -d "Email=nobody@campus.ac.th&Password=wrongpass" $B/login | grep -o 'Email or password is incorrect.')
check "2  wrong password and unknown email: same message" $([ -n "$a" ] && [ "$a" = "$b" ]; echo $?) "$a/$b"
# 4
id=$(newlisting alice "Casio fx-991EX calculator" 150000 2 "$PNG" "$PNG")
first=$(page x / | grep -o 'href="/listing?id=[0-9]*"' | head -1)
check "4  post with two photos: first on the board, price shown" $([ "$(Q "select count(*) from listing_photos where listing_id=$id")" = 2 ] && [ "$first" = "href=\"/listing?id=$id\"" ] && page x / | grep -q '150.000'; echo $?) "$first"
# 5
t=$(tok alice "/listing/edit?id=$id")
post alice "/listing/edit?id=$id" -F "__RequestVerificationToken=$t" -F "Input.Title=Casio fx-991EX, like new" -F "Input.Description=Used for one semester, works fine." -F "Input.Price=120000" -F "Input.ItemCondition=good" -F "Input.CategoryId=2" >/dev/null
p=$(page alice "/listing?id=$id"); check "5  edit title and price: 'Changes saved.'" $([[ "$p" == *"Changes saved."* && "$p" == *"like new"* && "$p" == *"120.000"* ]]; echo $?) "content"
# 6
id2=$(newlisting bob "Desk lamp, warm light" 0 3 "$PNG")
p=$(page x "/listings?q=casio&category=electronics&max=200000"); check "6  search 'casio' in Electronics, max 200.000: only the calculator" $([[ "$p" == *"fx-991EX"* && "$p" != *"Desk lamp"* && "$p" == *"1 listing"* ]]; echo $?) "content"
# 7
offer bob $id 90000 >/dev/null; offer bob $id 95000 >/dev/null
e=$(Q "select amount from offers where listing_id=$id and buyer_id=$(uid bob) and status='pending'")
oid=$(Q "select id from offers where listing_id=$id and buyer_id=$(uid bob)")
t=$(tok bob "/offers?tab=sent"); post bob "/offers?handler=Withdraw&offerId=$oid" --data-urlencode "__RequestVerificationToken=$t" >/dev/null
w=$(Q "select status from offers where id=$oid"); offer bob $id 100000 >/dev/null
r=$(Q "select count(*) from offers where listing_id=$id and buyer_id=$(uid bob) and status='pending' and amount=100000")
check "7  make, edit, withdraw and remake an offer" $([ "$e" = 95000 ] && [ "$w" = withdrawn ] && [ "$r" = 1 ]; echo $?) "$e $w $r"
# 8
offer carol $id 80000 >/dev/null
boid=$(Q "select id from offers where listing_id=$id and buyer_id=$(uid bob) and status='pending'")
t=$(tok alice "/offers?tab=received"); post alice "/offers?handler=Accept&offerId=$boid" --data-urlencode "__RequestVerificationToken=$t" >/dev/null
check "8  accept one of two offers: other declined, listing reserved" $([ "$(Q "select status from offers where id=$boid")" = accepted ] && [ "$(Q "select status from offers where listing_id=$id and buyer_id=$(uid carol)")" = declined ] && [ "$(Q "select status from listings where id=$id")" = reserved ]; echo $?) "statuses"
# 9
id3=$(newlisting alice "Physics textbook, 10th edition" 60000 1 "$PNG")
offer bob $id3 50000 >/dev/null
t=$(tok alice "/listing?id=$id3"); post alice "/listing?id=$id3&handler=Status" --data-urlencode "__RequestVerificationToken=$t" -d "to=reserved" >/dev/null
d1=$(Q "select status from offers where listing_id=$id3")
offer carol $id3 55000 >/dev/null 2>&1   # refused: the item is reserved
t=$(tok alice "/listing?id=$id3"); post alice "/listing?id=$id3&handler=Status" --data-urlencode "__RequestVerificationToken=$t" -d "to=sold" >/dev/null
d2=$(Q "select count(*) from offers where listing_id=$id3 and status='pending'")
check "9  mark reserved, then sold: pending offers declined each time" $([ "$d1" = declined ] && [ "$d2" = 0 ] && [ "$(Q "select status from listings where id=$id3")" = sold ]; echo $?) "$d1 $d2"
# 10
t=$(tok alice "/listing?id=$id"); post alice "/listing?id=$id&handler=Status" --data-urlencode "__RequestVerificationToken=$t" -d "to=sold" >/dev/null
t=$(tok bob "/review/new?listingId=$id"); post bob "/review/new?listingId=$id" --data-urlencode "__RequestVerificationToken=$t" -d "Input.Rating=5&Input.Comment=Great" >/dev/null
loc=$(curl -s -o /dev/null -w '%{redirect_url}' -b $J/bob "$B/review/new?listingId=$id")
check "10 review, then a second one is refused" $([ "$(Q "select count(*) from reviews where listing_id=$id")" = 1 ] && [[ "$loc" == *"/review/edit"* ]]; echo $?) "$loc"
# 11
mt=$(page carol "/listing?id=$id2" | grep -o 'name="csrf" content="[^"]*"' | sed 's/.*content="//;s/"$//')
on=$(curl -s -b $J/carol -H "RequestVerificationToken: $mt" -d "listingId=$id2" $B/api/wishlist); off=$(curl -s -b $J/carol -H "RequestVerificationToken: $mt" -d "listingId=$id2" $B/api/wishlist)
check "11 heart on, then off (JSON, no reload)" $([[ "$on" == *'"saved":true'* && "$off" == *'"saved":false'* ]]; echo $?) "$on $off"
# 12
t=$(tok alice "/listing?id=$id"); post alice "/listing?id=$id&handler=Delete" --data-urlencode "__RequestVerificationToken=$t" >/dev/null
check "12 delete a sold listing: refused with a message" $([ "$(Q "select count(*) from listings where id=$id")" = 1 ] && page alice "/listing?id=$id" | grep -q "sold listing can"; echo $?) "still there?"
# 13 + 20
id4=$(newlisting carol "Bike lock with two keys" 25000 5 "$PNG")
ph=$(Q "select file_name from listing_photos where listing_id=$id4")
curl -s -o "$W/got.png" $B/photo/$ph; same=$(cmp -s "$PNG" "$W/got.png"; echo $?)
t=$(tok carol "/listing?id=$id4"); post carol "/listing?id=$id4&handler=Delete" --data-urlencode "__RequestVerificationToken=$t" >/dev/null
gone=$(curl -s -o /dev/null -w '%{http_code}' $B/photo/$ph)
check "13 delete an available listing: listing and photos removed" $([ "$(Q "select count(*) from listings where id=$id4")" = 0 ] && [ "$(Q "select count(*) from photo_files where file_name='$ph'")" = 0 ]; echo $?) "rows left"
# 14
loc=$(curl -s -o /dev/null -w '%{redirect_url}' $B/listing/new); check "14 /listing/new while logged out: sent to log in" $([[ "$loc" == *"/login?next="* ]]; echo $?) "$loc"
# 15
c=$(curl -s -o /dev/null -w '%{http_code}' -b $J/carol "$B/listing/edit?id=$id2")
check "15 another student's edit page: 403" $([ "$c" = 403 ]; echo $?) "$c"
# 16
c=$(post bob "/listing?id=$id2&handler=Report" -d "reason=no+token+here"); check "16 form sent without the anti-forgery token: 400, nothing saved" $([ "$c" = 400 ] && [ "$(Q "select count(*) from reports")" = 0 ]; echo $?) "$c"
# 17
id5=$(newlisting carol "<script>alert(1)</script>" 1000 6 "$PNG")
p=$(page x "/listing?id=$id5"); check "17 <script> as a title: shown as text" $([[ "$p" == *"&lt;script&gt;alert(1)&lt;/script&gt;"* && "$p" != *"<script>alert(1)"* ]]; echo $?) "not escaped"
# 18
t=$(tok carol /listing/new)
o1=$(curl -s -b $J/carol -c $J/carol -F "__RequestVerificationToken=$t" -F "Input.Title=Notes for calculus" -F "Input.Description=Used for one semester, works fine." -F "Input.Price=1000" -F "Input.ItemCondition=good" -F "Input.CategoryId=1" -F "photos=@$FAKE;type=image/jpeg" $B/listing/new)
t=$(tok carol /listing/new)
o2=$(curl -s -b $J/carol -c $J/carol -F "__RequestVerificationToken=$t" -F "Input.Title=Notes for calculus" -F "Input.Description=Used for one semester, works fine." -F "Input.Price=1000" -F "Input.ItemCondition=good" -F "Input.CategoryId=1" -F "photos=@$BIG;type=image/png" $B/listing/new)
check "18 text file renamed .jpg, and a 5 MB image: both refused" $([[ "$o1" == *"is not a JPEG, PNG or WebP image."* && "$o2" == *"2 MB"* ]] && [ "$(Q "select count(*) from listings where title='Notes for calculus'")" = 0 ]; echo $?) "messages"
# 19
c=$(curl -s -o /dev/null -w '%{http_code}' -b $J/bob $B/admin/categories); check "19 a student opens /admin/categories: 403" $([ "$c" = 403 ]; echo $?) "$c"
check "20 photo served byte for byte; 404 after its listing is deleted" $([ "$same" = 0 ] && [ "$gone" = 404 ]; echo $?) "same=$same gone=$gone"
# 3
t=$(tok bob /profile); post bob /logout --data-urlencode "__RequestVerificationToken=$t" >/dev/null
loc=$(curl -s -o /dev/null -w '%{redirect_url}' -b $J/bob $B/offers); check "3  log out (POST with token): login cookie removed" $([[ "$loc" == *"/login"* ]]; echo $?) "$loc"
echo; echo "$pass passed, $fail failed"
[ "$fail" = 0 ]
