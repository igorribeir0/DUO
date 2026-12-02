import json, urllib.request, urllib.error, uuid, io, zipfile, xml.etree.ElementTree as ET
import os, subprocess, time, base64, hmac, hashlib, struct
from datetime import datetime
from zoneinfo import ZoneInfo

BASE="http://127.0.0.1:5088"
def call(method,path,token=None,body=None,expected=(200,),admin=None):
    headers={"Content-Type":"application/json"}
    if token: headers["Authorization"]="Bearer "+token
    if admin: headers["X-Duo-Admin-Session"]=admin
    req=urllib.request.Request(BASE+path,data=json.dumps(body).encode() if body is not None else None,headers=headers,method=method)
    try:
        with urllib.request.urlopen(req,timeout=30) as response:
            status,data,ctype=response.status,response.read(),response.headers.get("Content-Type","")
    except urllib.error.HTTPError as error:
        status,data,ctype=error.code,error.read(),error.headers.get("Content-Type","")
    assert status in expected, f"{method} {path}: expected {expected}, received {status}"
    return json.loads(data) if data and "json" in ctype else data

def account(password=None):
    email=str(uuid.uuid4())+"@example.test"
    password=password or ("DuoTest!"+uuid.uuid4().hex)
    call("POST","/api/auth/register",body={"name":"CI account","email":email,"password":password},expected=(200,201))
    data=call("POST","/api/auth/login",body={"email":email,"password":password})
    return data["accessToken"],password

a,pw=account()
b,owner_pw=account()
today=datetime.now(ZoneInfo("America/Sao_Paulo")).date()
month=today.strftime("%Y-%m")
wallet=call("POST","/api/wallets",a,{"name":"CI wallet","type":4,"initialBalance":100,"color":"#173d35"},(201,))
category=call("POST","/api/categories",a,{"name":"CI expense","type":2,"icon":"wallet","color":"#173d35"},(201,))
wid,cid=wallet["id"],category["id"]
expense={"walletId":wid,"categoryId":cid,"description":"=1+1 private","amount":80,"type":2,"date":today.isoformat()}
call("POST","/api/transactions",a,expense,(201,))
call("POST","/api/transactions",b,expense,(404,))
call("PUT","/api/planning/budgets",a,{"month":month,"categoryId":cid,"limit":100,"expectedUpdatedAt":None},(204,))
call("PUT","/api/planning/budgets",b,{"month":month,"categoryId":cid,"limit":100,"expectedUpdatedAt":None},(404,))
budgets=call("GET","/api/planning/budgets?month="+month,a)["budgets"]
assert len(budgets)==1 and budgets[0]["spent"]==80 and budgets[0]["status"]=="warning"
assert not call("GET","/api/planning/budgets?month="+month,b)["budgets"]
assert call("GET","/api/planning/alerts",a)["budgets"][0]["status"]=="warning"
assert not call("GET","/api/planning/alerts",b)["budgets"]
report=call("GET","/api/reports?month="+month,a)
assert report["expenses"]==80 and len(report["rows"])==1
assert not call("GET","/api/reports?month="+month,b)["rows"]
xlsx=call("GET","/api/reports/xlsx?month="+month,a)
with zipfile.ZipFile(io.BytesIO(xlsx)) as z:
    root=ET.fromstring(z.read("xl/worksheets/sheet1.xml"))
    ns={"s":"http://schemas.openxmlformats.org/spreadsheetml/2006/main"}
    assert not root.findall(".//s:f",ns)
    assert any(x.text=="=1+1 private" for x in root.findall(".//s:t",ns))
request={"requestId":str(uuid.uuid4()),"kind":"support","message":"CI private support message"}
one=call("POST","/api/account/support",a,request)
two=call("POST","/api/account/support",a,request)
assert one["id"]==two["id"]
assert not call("GET","/api/account/support",b)
call("GET","/api/admin/status",a,expected=(401,403,404))
call("GET","/api/reports",expected=(401,))
call("POST","/api/membership/checkout",a,{"plan":"individual","expectedMonthlyCents":1990},(503,))
assert call("GET","/api/account/reminders",a)=={"enabled":False,"available":False}
call("PUT","/api/account/reminders",a,{"enabled":True},(503,))
call("PUT","/api/account/reminders",a,{"enabled":False},(204,))
call("POST","/api/account/support/"+one["id"]+"/cancel",b,expected=(404,))
call("POST","/api/account/support/"+one["id"]+"/cancel",a,expected=(204,))
print("PASS: accounts, wallet, ownership, budget, alerts, report, XLSX, support idempotency, admin denial and disabled checkout, reminder opt-out and support cancellation")
# Separate account for financial module regression; no live payments or external services.
c,_=account('Duo'+str(uuid.uuid4().int % 1000).zfill(3))
cw=call("POST","/api/wallets",c,{"name":"CI planning wallet","type":4,"initialBalance":200,"color":"#173d35"},(201,))["id"]
bill_req={"requestId":str(uuid.uuid4()),"description":"CI bill","amount":25,"type":2,"categoryId":None,"dueDate":today.isoformat(),"months":2}
series=call("POST","/api/bills",c,bill_req,(201,))["seriesId"]
assert call("POST","/api/bills",c,bill_req)["seriesId"]==series
bill=next(x for x in call("GET","/api/bills?month="+month,c)["bills"] if x["seriesId"]==series)
assert not call("GET","/api/bills?month="+month,b)["bills"]
bill_path="/api/bills/"+bill["id"]
settle={"walletId":cw,"date":today.isoformat(),"expectedUpdatedAt":bill["updatedAt"]}
call("POST",bill_path+"/settle",b,settle,(404,))
call("POST",bill_path+"/settle",c,settle)
call("POST",bill_path+"/settle",c,settle,(409,))
assert call("GET","/api/reports?month="+month,c)["expenses"]==25
bill=next(x for x in call("GET","/api/bills?month="+month,c)["bills"] if x["seriesId"]==series)
call("POST",bill_path+"/reverse",c,{"expectedUpdatedAt":bill["updatedAt"]})
assert call("GET","/api/reports?month="+month,c)["expenses"]==0
goal_req={"requestId":str(uuid.uuid4()),"title":"CI goal","target":100,"dueDate":None,"coupleId":None}
gid=call("POST","/api/goals",c,goal_req,(201,))["id"]
assert call("POST","/api/goals",c,goal_req)["id"]==gid
assert not call("GET","/api/goals",b)["goals"]
contribution={"requestId":str(uuid.uuid4()),"amount":30,"withdrawal":False}
call("POST","/api/goals/"+gid+"/contributions",b,contribution,(404,))
event=call("POST","/api/goals/"+gid+"/contributions",c,contribution)
assert call("POST","/api/goals/"+gid+"/contributions",c,contribution)["id"]==event["id"]
assert call("GET","/api/goals",c)["goals"][0]["saved"]==30
card=call("POST","/api/cards",c,{"requestId":str(uuid.uuid4()),"name":"CI card","creditLimit":500,"dueDay":15},(201,))["id"]
purchase={"requestId":str(uuid.uuid4()),"description":"CI installment","amount":100,"installments":3,"purchaseDate":today.isoformat(),"firstBillMonth":month+"-01"}
card_path="/api/cards/"+card
call("POST",card_path+"/purchases",b,purchase,(404,))
call("POST",card_path+"/purchases",c,purchase,(201,))
call("POST",card_path+"/purchases",c,purchase,(409,))
assert not call("GET","/api/cards",b)
card_data=call("GET","/api/cards",c)[0]
assert card_data["outstanding"]==100 and card_data["available"]==400
assert len(card_data["bills"])==3
assert round(sum(x["amount"] for x in card_data["bills"]),2)==100
assert call("GET","/api/insights?month="+month,c)["focus"]["expenses"]==0
assert call("GET","/api/insights?month="+month,a)["focus"]["expenses"]==80
assert call("GET","/api/insights?month="+month,b)["focus"]["expenses"]==0
print("PASS: bill settlement/reversal, ownership, goal idempotency, card installments and insights isolation")
# Separate local server for owner-only operations. Credentials are ephemeral test fixtures.
owner=call("GET","/api/auth/me",b)["userId"]
target=call("GET","/api/auth/me",a)["userId"]
# The disposable database's email flag is a test fixture, not a production bypass.
subprocess.run(["psql","-h","localhost","-U","duo_test","-d","duo_release_test","-v","ON_ERROR_STOP=1",
    "-c",'UPDATE "AspNetUsers" SET "EmailConfirmed"=true WHERE "DomainUserId" = '+ "'"+str(uuid.UUID(target))+"'"],
    env={**os.environ,"PGPASSWORD":"local_ci_only"},check=True,stdout=subprocess.DEVNULL)
request={"requestId":str(uuid.uuid4()),"kind":"deletion","message":"CI explicit deletion request","password":pw}
ticket=call("POST","/api/account/support",a,request)
secret=base64.b32encode(os.urandom(20)).decode()
env={**os.environ,"Duo__Admin__Enabled":"true","Duo__Admin__OwnerUserId":owner,"Duo__Admin__TotpSecret":secret,
    "Duo__Admin__AllowCourtesyPasses":"true","Duo__Admin__AllowAccountErasure":"true","Duo__Billing__RequireSubscription":"true"}
# The owner password is obtained from account() above, never logged.
with open("/tmp/duo-ci-admin.log","w") as log:
    process=subprocess.Popen(["dotnet","run","--project","backend/Duo.Api","--no-build","--no-launch-profile","--urls","http://127.0.0.1:5089"],env=env,stdout=log,stderr=subprocess.STDOUT)
    try:
        BASE="http://127.0.0.1:5089"
        for _ in range(60):
            try:
                call("GET","/ready");break
            except (OSError,AssertionError):time.sleep(1)
        else:raise AssertionError("Admin test server not ready")
        call("GET","/api/admin/status",a,expected=(401,403))
        assert call("GET","/api/admin/status",b)["available"]
        step=int(time.time())//30
        digest=hmac.new(base64.b32decode(secret),struct.pack(">Q",step),hashlib.sha1).digest()
        offset=digest[-1]&15
        code=str((int.from_bytes(digest[offset:offset+4],"big")&0x7fffffff)%1000000).zfill(6)
        unlocked=call("POST","/api/admin/unlock",b,{"password":owner_pw,"code":code})
        admin=unlocked["token"]
        reason="CI authorized administrative test"
        call("POST","/api/wallets",a,{"name":"Blocked","type":4,"initialBalance":0,"color":"#173d35"},(402,))
        assert call("GET","/api/membership/me",a)["kind"]=="required"
        call("POST","/api/admin/users/"+target+"/courtesy/grant",b,{"confirmUserId":target,"reason":reason,"days":30,"permanent":False},admin=admin)
        assert call("GET","/api/membership/me",a)["kind"]=="courtesy"
        call("POST","/api/wallets",a,{"name":"Courtesy wallet","type":4,"initialBalance":0,"color":"#173d35"},(201,))
        call("POST","/api/admin/users/"+target+"/courtesy/revoke",b,{"confirmUserId":target,"reason":reason,"days":None,"permanent":False},admin=admin)
        assert call("GET","/api/membership/me",a)["kind"]=="required"
        call("POST","/api/wallets",a,{"name":"Blocked again","type":4,"initialBalance":0,"color":"#173d35"},(402,))
        assert len(call("GET","/api/reports?month="+month,a)["rows"])==1
        queue=call("POST","/api/admin/support/list",b,{"reason":reason},admin=admin)
        assert any(t["id"]==ticket["id"] for t in queue["tickets"])
        call("POST","/api/admin/support/"+ticket["id"]+"/erase",a,{"confirmRequestId":ticket["id"],"reason":reason},(401,403))
        call("POST","/api/admin/support/"+ticket["id"]+"/erase",b,{"confirmRequestId":ticket["id"],"reason":reason},admin=admin)
        call("GET","/api/auth/me",a,expected=(401,))
        assert call("GET","/api/auth/me",b)["userId"]==owner
        print("PASS: owner MFA, unauthorized admin denial, courtesy grant/revoke, independent account erasure and session invalidation")
    finally:
        process.terminate()
        try:process.wait(timeout=10)
        except subprocess.TimeoutExpired:process.kill()

