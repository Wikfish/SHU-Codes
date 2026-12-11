#pragma once
#include<vector>
#include<iostream>
#include<queue>
#include<utility>//用于tuple表示坐标and距离
using std::vector;
using std::queue;
using std::tuple;
using std::pair;
template<typename VEC>
void TypePrint(const vector<VEC>& vec)
{
	for (const VEC& x : vec)
	{
		std::cout << x << ' ';
	}
	std::cout << std::endl;
}
template<typename ARR, size_t N>
void TypePrint(const ARR(&vec)[N])
{
	for (const ARR& x : vec)
	{
		std::cout << x << ' ';
	}
	std::cout << std::endl;
}
class mazeBFS {
private:
	int V;
	int endIndex;
	vector<vector<char>> maze;
	vector<vector<bool>> solverList;
	queue<tuple<int, int, int>> solverQ;
	queue<tuple<int, int, int>> makerQ;
	inline  static std::pair<int, int> makerDir[4] = {
		{2,0},//下
		{0,2},//右
		{-2,0},//上
		{0,-2}//左
	};//表示移动方向的数组
	static constexpr char WALL = '#';
	static constexpr char PATH = '.';
	static constexpr char START = 'S';
	static constexpr char END = 'E';
public:
	mazeBFS(int scale);
	void addPath(int x, int y);
	void showMaze();
	void searchEnd();
	void mazeRandMaker();
	void pathMaker(int x, int y, bool& iam, const int dir, const int maxStep);
};
void newGame();
int getRandomStep(int maxRandStep);