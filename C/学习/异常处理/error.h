#include<exception>
#include<iostream>
#include<string>
#include<format>
#include<mutex>
//1、自定义错误类
class myException :public std::exception
{
public:
	explicit myException(const std::string& exc) :msg(exc) {}
	/*
	这里使用了explicit这个关键字，它可以防止隐式类型转换
	例如：
	myException a = "Are you OK?"
	没加excplicit的话，这样的语句就是合法的，但是你肯定不希望自己的自定义异常可以这样初始化
	用赋值运算符进行初始化就只允许把myException a赋值给myException b这样，也就是
	myException a = myException b("right!");
	*/ 
	const char* what() const noexcept override
	//const char*是c风格字符串的类型
	//const noexcept override分别表示
	//const常成员函数（不修改传入的成员变量） 
	//noexcept不会抛出异常，假如抛出异常，会调用std::terminate使程序中止 
		//std::terminate是一般自动调用的
	//override重写，表示这是对父类一个函数的重写，加上之后更明确
		
	{
		return msg.c_str();
		//c_str()是一个string类型的方法，可以返回C风格的相同字符串
	}
	/*
	const std::string what()
	{
		return msg;
	}
	原本考虑这样写，不过因为what()函数是继承父类exception的what()后进行的一个重写（也就是利用了多态特性）
	需要函数签名一致
	*/
	
private:
	std::string msg;
};
//2、分级别的日志类


enum class LogLevel {
	DEBUG,
	INFO,
	WARNING,
	ERROR,
	CRITICAL
};//复杂知识点1
class Log
{
private:
	inline static std::string Levelnames[5] = { "DEBUG","INFO","WARNING","ERROR","CRITICAL" };//inline允许静态成员直接在类中初始化，这是C++17的规则
	inline static LogLevel currentlevel = LogLevel::DEBUG;
	inline static std::mutex LogMutex;//复杂知识点2
public:
	static void ShowLog(const LogLevel level,const std::string& msg, const int line, const char* file)
	{
		std::lock_guard<std::mutex> lock(LogMutex);
		if (level < currentlevel)return;
		//根据调用时传入的日志等级和当前环境下日志等级进行比较来判断是否打印
		std::cerr << std::format("[{}]:文件 {} 在第 {} 行出现错误：{}", Levelnames[static_cast<int>(level)], file, line, msg) << std::endl;
	}
	static void SetLogLevel(LogLevel t)
	{
		currentlevel = t;
		std::cout << "当前测试环境：" << Levelnames[static_cast<int>(currentlevel)] << std::endl;
	}

};
#define SL(level,msg) Log::ShowLog(level,msg,__LINE__,__FILE__)
/*
复杂1笔记
enum是枚举的意思，这里相当于定义了一个新的类型LogLevel类，他的元素只能是{}内的
1、
LogLevel currentlevel = LogLevel::DEBUG;
这样可以创建一个名为test1的变量，类型LogLevel，值为INFO。注意的是，要加作用域
2、
int LevelNum = static_cast<int>(currentlevel);
static_cast<T>用于显示类型转换，相比于隐式的更安全，更能凸显出程序员意图
像这样可以把currentlevel里面存储的DEBUG转换为整数值赋值给LevelNum
 DEBUG值在枚举里面是第一个元素，对应0，类似地INFO对应1
 
 复杂2笔记
 mutex是一个状态锁变量类型，定义在mutex库里面，主要用于防止多线程操作同一块内存的时候遇到的各种问题
 
 例如在上面的错误处理，我可能一次性要输出两个信息
	"[ERROR]文件 源.cpp 在第 10 行出现错误：xxx"
	"[CRITICAL]文件 源.cpp 在第 11 行出现错误：xxx"
 可能会因为cerr内部缓冲区问题变成输出
	"[ERROR][CRITICAL]文件文件"
	"源.cpp 源.cpp 第第 1011"
 这种乱码
 
 因此需要mutex作为状态锁，当一个线程在输出日志的时候，挂上一个状态锁，表示cerr的缓存
 正在使用，其他线程想输出日志的时候就要等待上一个线程输出完他的日志
 这里只讲针对静态类成员函数的mutex状态锁
 inline static std::mutex LogMutex;
 在类中定义一个静态mutex类型的变量LogMutex，作为这个类共用的状态锁
 std::lock_guard<std::mutex> lock(LogMutex);
 在可能发生多线程竞争的函数开始加上这一句代码，具体含义如下
 std::lock_guard：一个类模板名，专门用于状态锁类型的操作（不只有mutex这一种状态锁）
 <std::mutex>：将要操作的状态锁的类型
 lock：类名
 lock(LogMutex)：lock调用构造函数，LogMutex作为参数
 lock_guard的构造函数自带上锁的代码，所以传入LogMutex后便会把这个锁锁上
 而他的析构函数自带解锁，无论上锁后有没有遇到错误导致提前中止函数，都会在函数运行结束的时候调用其析构函数，达到解锁的功能
 事实上程序员可以自己写上锁和解锁，不过这样太麻烦了，使用lock_guard主要是自动管理状态锁
*/