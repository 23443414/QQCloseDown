namespace ShutdownAssistant.QQ;

public static class QqCommandMenu
{
    public const string Text =
        """
        请选择指令（发数字或同名文字均可）：
        0 显示菜单
        1 立即关机
        2 3分钟后关机
        3 XX分钟后关机（先发 3，再发分钟数；或直接发：3 30）
        4 开关机状态
        5 取消关机（直接取消，无需任务码/动态码）
        6 配对动态码（也可直接发电脑上的 8 位配对码）
        7 绑定长期码（先发 7，再发验证器 6 位动态码）
        """;
}
