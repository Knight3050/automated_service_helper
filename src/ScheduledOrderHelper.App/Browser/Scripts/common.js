(() => {
  const hostname = window.location.hostname.toLowerCase();
  const visibleText = (document.body?.innerText || "").replace(/\s+/g, " ");
  const onLoginPage = hostname === "login.taobao.com" || /登录淘宝|密码登录|短信登录/.test(visibleText);
  return {
    ok: true,
    data: { loggedIn: !onLoginPage },
    error: null
  };
})();
