#pragma once
#include <iostream>
#include <format>
#include <string>

// 前向声明
class SecuritySystem;

// 友元类
class SecurityAdmin 
{
public:
    void viewAllLogs(const SecuritySystem& system);
    void resetSystem(SecuritySystem& system);
};

// 另一个类，其成员函数作为友元
class Auditor 
{
public:
    void auditSecurity(const SecuritySystem& system);
    void generateReport(const SecuritySystem& system);
};

// 主类，包含私有数据
class SecuritySystem 
{
private:
    int securityLevel{ 5 };//列表初始化，更明显地区分于函数调用，同时可以防止数据精度缺失
    std::string adminPassword{ "password" };
    mutable int accessCount{ 0 }; // 使用mutable允许在const成员函数中修改
    // 私有方法
    void logAccess(const std::string& user) const {
        ++accessCount;
        std::cout << std::format("Access logged by: {:s}, total accesses: {:d}\n", user, accessCount);
        //format格式化输出，比cout更好看，printf更安全，花括号{}作为占位符，可以在花括号里面增加:s这样来强制要求接受的数据类型，增强安全性和可读性
    }
public:
    SecuritySystem() = default;
    // 公共接口
    [[nodiscard]] bool isSecure() const {
        return securityLevel > 3;
    }
    //[[nodiscard]]关键字可以避免编译器忽略函数返回值
    void setSecurityLevel(int level) {
        securityLevel = level;
    }

    // 声明友元
    friend class SecurityAdmin; // 整个类作为友元
    friend void Auditor::auditSecurity(const SecuritySystem& system); // 特定成员函数作为友元
    friend void globalSecurityCheck(const SecuritySystem& system); // 全局函数作为友元

    // C++20 特性：使用concept约束的友元函数模板
    template<typename T>
        requires std::integral<T>
    friend void debugSecurityLevel(const SecuritySystem& system, T debugCode);
};

// 友元全局函数声明
void globalSecurityCheck(const SecuritySystem& system);

// 友元函数模板声明
template<typename T>
    requires std::integral<T>
void debugSecurityLevel(const SecuritySystem& system, T debugCode);