// 作用：验证真实名字只来自本人的正常游戏会话，禁用所有隐藏与旁观分支。
using System;
using DT_Tools.Foundation.Features.ShowTrueName;

static void Check(bool value) { if (!value) throw new Exception("本人名字边界不符"); }
bool Own(bool on=true, ulong uid=25, string login="account", string actor="account", bool same=true, int selected=4, int local=4)
    => NamePolicy.Owns(on,uid,login,actor,same,selected,local);
Check(Own());
Check(!Own(on:false)); Check(!Own(uid:0)); Check(!Own(login:"")); Check(!Own(login:null));
Check(!Own(actor:"remote")); Check(!Own(actor:null)); Check(!Own(actor:"Account"));
Check(!Own(same:false)); Check(!Own(selected:5)); Check(!Own(selected:-1,local:-1));
int accepted = 0;
for (int mask=0; mask<2048; mask++)
{
    bool B(int bit) => (mask & (1 << bit)) != 0;
    bool eligible = NamePolicy.Eligible(B(0),B(1),B(2),B(3),B(4));
    bool actual = NamePolicy.Visible(eligible,B(5),B(6),B(7),B(8),B(9),B(10));
    Check(actual == (mask == (3|128|512|1024))); if (actual) accepted++;
}
Check(accepted == 1);
Console.WriteLine("本人姓名：11 个归属/账号测试、全部 2048 种可见性组合通过；唯一接受本人相机、原生人物和表情可见、无过场的普通存活对局。");
if (args.Length == 2) NativeContract.Verify(args[0], args[1]);
