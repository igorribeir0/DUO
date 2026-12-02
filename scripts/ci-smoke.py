import json, urllib.request, urllib.error, uuid, io, zipfile, xml.etree.ElementTree as ET
from datetime import datetime
from zoneinfo import ZoneInfo

BASE="http://127.0.0.1:5088"
def call(method,path,token=None,body=None,expected=(200,)):
    headers={"Content-Type":"application/json"}
    if token: headers["Authorization"]="Bearer "+token
    req=urllib.request.Request(BASE+path,data=json.dumps(body).encode() if body is not None else None,headers=headers,method=method)
    try:
        with urllib.request.urlopen(req,timeout=30) as response:
            status,data,ctype=response.status,response.read(),response.headers.get("Content-Type","")
    except urllib.error.HTTPError as error:
        status,data,ctype=error.code,error.read(),error.headers.get("Content-Type","")
    assert status in expected, f"{method} {path}: expected {expected}, received {status}"
    return json.loads(data) if data and "json" in ctype else data

def account():
    email=str(uuid.uuid4())+"@example.test"
    password="DuoTest!"+uuid.uuid4().hex
    call("POST","/api/auth/register",body={"name":"CI account","email":email,"password":password},expected=(200,201))
    data=call("POST","/api/auth/login",body={"email":email,"password":password})
    return data["accessToken"],password

a,pw=account()
b,_=account()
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
print("PASS: accounts, wallet, ownership, budget, alerts, report, XLSX, support idempotency, admin denial and disabled checkout")
