#pragma once
#include<string>
#include<mutex>
#include <filesystem>
enum class LogLevel {
	DEBG,
	INFO,
	WARN,
	ERRO,
	CRIT
};
class log
{
private:
	inline static std::string Levelnames[5] = { "DEBG","INFO","WARN","ERRO","CRIT" };//inline允许静态成员直接在类中初始化，这是C++17的规则
	inline static LogLevel currentlevel = LogLevel::DEBG;
	inline static std::mutex LogMutex;
public:
	static void showLog(const LogLevel level, const std::string& msg, const int line, const char* file);
	static void setLogLevel(LogLevel t);
};
#define SHOW_LOG(level,msg) log::showLog(level,msg,__LINE__,__FILE__)