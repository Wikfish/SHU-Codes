#include "friend.h"

// SecurityAdmin 成员函数实现
void SecurityAdmin::viewAllLogs(const SecuritySystem& system) 
{
    // 可以访问私有成员
    std::cout << std::format(
        "Security Admin View:\n"
        "  Security Level: {}\n"
        "  Admin Password: {}\n"
        "  Access Count: {}\n",
        system.securityLevel,
        system.adminPassword,
        system.accessCount
    );
    system.logAccess("SecurityAdmin");
}

void SecurityAdmin::resetSystem(SecuritySystem& system) 
{
    system.securityLevel = 10;
    system.adminPassword = "NewSecurePassword456";
    system.accessCount = 0;
    std::cout << "System has been reset by Security Admin\n";
}

// Auditor 成员函数实现
void Auditor::auditSecurity(const SecuritySystem& system) 
{
    // 只有这个函数是友元，可以访问私有成员
    std::cout << std::format(
        "Security Audit Report:\n"
        "  Current Security Level: {}\n"
        "  System Secure: {}\n"
        "  Total Accesses: {}\n",
        system.securityLevel,
        system.isSecure() ? "YES" : "NO",
        system.accessCount
    );
    system.logAccess("Auditor");
}

void Auditor::generateReport(const SecuritySystem& system) 
{
    // 这个函数不是友元，只能访问公共接口
    std::cout << std::format(
        "Public Audit Report:\n"
        "  System Secure: {}\n",
        system.isSecure() ? "YES" : "NO"
    );
    // 不能访问私有成员:
    // std::cout << system.securityLevel; // 错误！
}

// 全局友元函数实现
void globalSecurityCheck(const SecuritySystem& system) 
{
    std::cout << std::format(
        "Global Security Check:\n"
        "  Level: {}, Password: {}, Accesses: {}\n",
        system.securityLevel, system.adminPassword, system.accessCount
    );
    system.logAccess("GlobalChecker");
}

// 友元函数模板实现
template<typename T>
    requires std::integral<T>
void debugSecurityLevel(const SecuritySystem& system, T debugCode) 
{
    std::cout << std::format(
        "Debug Info [Code: {}]:\n"
        "  Security Level: {}\n"
        "  Access Count: {}\n",
        debugCode, system.securityLevel, system.accessCount
    );
}

// 显式实例化模板
//就是告诉编译器先把这些类型的模板函数实例化，而不是编译的时候再进行
//可以提高运行速度，尤其是一些大型模板
//另外可以把模板的实现放在隐藏的头文件里面，达到保密的效果
//缺点是，这样的模板只可以实例化这两种类型的
template void debugSecurityLevel<int>(const SecuritySystem&, int);
template void debugSecurityLevel<long>(const SecuritySystem&, long);