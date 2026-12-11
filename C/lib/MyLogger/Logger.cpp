#ifdef _WIN32
#define _CRT_SECURE_NO_WARNINGS
#endif
#include"Logger.hpp"
#include<format>
#include<iostream>
#include<chrono>
#include<iomanip>
#include<filesystem>
void log::showLog(const LogLevel level, const std::string& msg, const int line, const char* file){
	if (level < currentlevel)return;
	std::lock_guard<std::mutex> lock(LogMutex);//状态锁防止多线程可能的输出混乱问题
	
	auto clockSystem = std::chrono::system_clock::now();
	std::time_t duration = std::chrono::system_clock::to_time_t(clockSystem);
	std::tm* localTime = std::localtime(&duration);
	auto since_epoch = clockSystem.time_since_epoch();
	auto millis = std::chrono::duration_cast<std::chrono::milliseconds>(since_epoch) % 1000;

	std::string filename = std::filesystem::path(file).filename().string();

	//使用stringstream处理时间部分
	std::stringstream time_ss;
	time_ss << std::put_time(localTime, "%Y-%m-%d %H:%M:%S") << "."
		<< std::setfill('0') << std::setw(3) << millis.count();

	// 主日志行使用 format（清晰可读）
	std::cerr << std::format("[{}] [{}] {} ({}):{}",
		time_ss.str(),
		Levelnames[static_cast<int>(level)],
		filename,
		line,
		msg) << std::endl;
}
void log::setLogLevel(LogLevel t){
	currentlevel = t;
	std::cout << "当前测试环境：" << Levelnames[static_cast<int>(currentlevel)] << std::endl;
}
