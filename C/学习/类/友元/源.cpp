#include "friend.h"
//consteval作为“编译时函数”的关键字
consteval int getDefaultDebugCode() 
{
    return 42;
}
//这个函数在编译的时候就会执行，而不是等到程序运行的时候跑到这一行才开始运行
//一般用于一些数学计算
//类似的关键字还有constexpr，作为“编译时或运行时函数”的关键字，也就是编译的时候执行，并且运行的时候可能会执行
int main() 
{
    //创建安全系统实例
    SecuritySystem system;
    //测试友元类
    std::cout << "1. 测试友元类 (SecurityAdmin):\n";
    SecurityAdmin admin;
    admin.viewAllLogs(system);
    admin.resetSystem(system);
    admin.viewAllLogs(system);
    std::cout << "\n";
    //测试友元成员函数
    std::cout << "2. 测试友元成员函数:\n";
    Auditor auditor;
    auditor.auditSecurity(system);    // 友元函数 - 可以访问私有成员
    auditor.generateReport(system);   // 非友元函数 - 只能访问公共接口
    std::cout << "\n";
    //测试友元全局函数
    std::cout << "3. 测试友元全局函数:\n";
    globalSecurityCheck(system);
    std::cout << "\n";
    //测试友元函数模板
    std::cout << "4. 测试友元函数模板 (C++20):\n";
    debugSecurityLevel(system, 100); // 使用int
    debugSecurityLevel(system, 200L); // 使用long，200L的L是一个后缀，表示这是一个long类型整数
    //consteval函数
    debugSecurityLevel(system, getDefaultDebugCode());
    std::cout << "\n";
    //测试公共接口
    std::cout << "5. 测试公共接口:\n";
    std::cout << std::format("System is secure: {}\n", system.isSecure() ? "YES" : "NO");
    system.setSecurityLevel(8);
    std::cout << std::format("After adjustment - System is secure: {}\n", system.isSecure() ? "YES" : "NO");
    return 0;
}