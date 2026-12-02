using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Duo.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;

namespace Duo.Tests;

public sealed class AdminAccessTokenTests
{
    private sealed class ProdEnvironment : IWebHostEnvironment
    {
        public string ApplicationName {get;set;}="DUO.Tests";
        public string EnvironmentName {get;set;}="Production";
        public string ContentRootPath {get;set;}="";
        public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider();
        public string WebRootPath {get;set;}="";
        public IFileProvider WebRootFileProvider {get;set;}=new NullFileProvider();
    }
    private sealed class KeyHandler(string body):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            Assert.Equal("https://duo.cloudflareaccess.com/cdn-cgi/access/certs",request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(body)});
        }
    }

    [Fact]
    public async Task RequiresSignedAssertionForExactHostAudienceAndIdentity()
    {
        const string issuer="https://duo.cloudflareaccess.com";
        const string email="owner@example.test";
        var audience=new string('a',64);
        using var rsa=RSA.Create(2048);
        var pub=rsa.ExportParameters(false);
        var key=new RsaSecurityKey(rsa){KeyId="test-key"};
        var jwks=JsonSerializer.Serialize(new{keys=new[]{new{kty="RSA",kid=key.KeyId,alg="RS256",
            n=Base64UrlEncoder.Encode(pub.Modulus!),e=Base64UrlEncoder.Encode(pub.Exponent!)}}});
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["Duo:Admin:OnlineEnabled"]="true",["Duo:Admin:AccessIssuer"]=issuer,
            ["Duo:Admin:AccessAudience"]=audience,["Duo:Admin:AccessEmail"]=email,
            ["Duo:Admin:AuditDirectory"]="/data/admin-audit"
        }).Build();
        using var http=new HttpClient(new KeyHandler(jwks));
        var gate=new AdminAccessGate(http,config,new ProdEnvironment());
        string Token(string aud,string address,string type,DateTime expiry,SecurityKey signingKey)
        {
            var jwt=new JwtSecurityToken(issuer,aud,new[]{new Claim("sub","owner"),new Claim("email",address),new Claim("type",type)},
                expires:expiry,signingCredentials:new SigningCredentials(signingKey,SecurityAlgorithms.RsaSha256));
            return new JwtSecurityTokenHandler().WriteToken(jwt);
        }
        async Task<bool> Check(string host,string? token)
        {
            var context=new DefaultHttpContext();
            context.Request.Host=new HostString(host);
            if(token!=null)context.Request.Headers["Cf-Access-Jwt-Assertion"]=token;
            return await gate.Allowed(context);
        }
        var expiry=DateTime.UtcNow.AddMinutes(2);
        var valid=Token(audience,email,"app",expiry,key);
        Assert.True(await Check(AdminAccessGate.AdminHost,valid));
        Assert.False(await Check("duolei.com.br",valid));
        Assert.False(await Check(AdminAccessGate.AdminHost,null));
        Assert.False(await Check(AdminAccessGate.AdminHost,Token("wrong",email,"app",expiry,key)));
        Assert.False(await Check(AdminAccessGate.AdminHost,Token(audience,"other@example.test","app",expiry,key)));
        Assert.False(await Check(AdminAccessGate.AdminHost,Token(audience,email,"service",expiry,key)));
        Assert.False(await Check(AdminAccessGate.AdminHost,Token(audience,email,"app",DateTime.UtcNow.AddMinutes(-2),key)));
        using var other=RSA.Create(2048);
        Assert.False(await Check(AdminAccessGate.AdminHost,Token(audience,email,"app",expiry,new RsaSecurityKey(other){KeyId=key.KeyId})));
    }
}
