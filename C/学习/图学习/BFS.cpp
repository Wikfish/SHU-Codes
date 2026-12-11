#include<vector>
#include<queue>
#include<utility>
#include<iostream>
#include<random>
#include"BFS.h"
mazeBFS::mazeBFS(int scale) : V(scale), endIndex(scale - 1) {
	maze.resize(V, vector<char>(V, WALL));
	solverList.resize(V, vector<bool>(V, false));
}
void mazeBFS::addPath(int x, int y) {
	if (x < 0 || y < 0 || x >= V || y >= V)return;
	maze[x][y] = PATH;
}
void mazeBFS::showMaze() {
	for (int i = 0; i < V; i++) {
		TypePrint(maze[i]);
	}
	std::cout << '\n';
}
void mazeBFS::searchEnd() {
	std::pair<int, int> searchDir[4] = {
		{1,0},
		{-1,0},
		{0,1},
		{0,-1}
	};
	//初始化寻路起点
	solverQ.push({ 0,0,0 });
	solverList[0][0] = true;
	//队列为空时停止寻路
	while (!solverQ.empty()) {
		//取出一个节点并将其在队列中删除
		auto [x, y, dis] = solverQ.front();
		solverQ.pop();
		//找到终点后输出最短路径并停止寻路
		if (x == endIndex && y == endIndex) {
			std::cout << "最短路程：" << dis << "步" << std::endl;
			return;
		}
		//探索这个节点的四个方向
		for (auto [dx, dy] : searchDir) {
			int tx = x + dx;
			int ty = y + dy;
			//越界则跳过这个方向
			if (tx<0 || tx>endIndex || ty<0 || ty>endIndex)continue;
			//如果目标方向是路径，并且没有被记录，则加入队列并记录
			if (maze[tx][ty] != WALL && !solverList[tx][ty]) {
				solverQ.push({ tx,ty,dis+1 });
				solverList[tx][ty] = true;
			}
		}
	}
	std::cout << "无解" << std::endl;
}
void mazeBFS::mazeRandMaker() {
	int maxRandStep = V / 10;//每次随机开路最远可以开多少步
	addPath(0, 0);//初始化(0,0)为起点
	makerQ.push({ 0, 0 ,0 });//初始化{0,0,0}进入队列
	//第一层循环控制树延申，每次循环是一个节点的延申
	while (1) {
		auto [x, y, lastDir] = makerQ.front();//取出一个队列中的节点，x，y作为本次循环起点的标记，lastDir记录生成这个节点时的方向，让下次移动垂直于这个方向
		bool is_anypath_maked = false;//判断这个节点是否垂直于生成他的方向成功地生成过路径
		makerQ.pop();//销毁取出的节点
		//第二层循环决定当前节点开路方向
		//0,2对应x上下方向，1,3对应y左右方向，经过运算后可以保证前进方向优先考虑垂直于上次的方向
		for (int i = (lastDir + 1) % 2; i < 4; i+=2) {
			int tx = x, ty = y;//临时坐标用于单个方向的延申
			int step = getRandomStep(maxRandStep);//随机一个不越界的生成路径步数
			int longStep = step * 2;
			pathMaker(x, y, is_anypath_maked, i, step);
			//两次垂直方向的生成路径都没有成功，继续朝着生成该节点时的方向生成节点
			if (i >= 2 && !is_anypath_maked) {
				pathMaker(x, y, is_anypath_maked, lastDir, longStep);
			}
		}
		//队列为空，树延申完毕
		if (makerQ.empty())break;
	}
	//更换起点和终点的标记
	maze[0][0] = START;
	maze[endIndex][endIndex] = END;
}
void mazeBFS::pathMaker(int x, int y, bool& iam, const int dir, const int maxStep) {
	auto [mx, my] = makerDir[dir];//获取生成路径方向
	int tx = x, ty = y;
	//判断是垂直还是水平方向生成
	if (mx == 0) {
		int hmy = my / 2;//用于打通两个偶数坐标之间的奇数坐标
		for (int j = 0; j < maxStep; j++) {
			ty += my;
			//越界回退
			if (ty > endIndex || ty < 0) {
				ty -= my;
				break;
			}
			//遇其他路径回退，防止同一节点被重复访问
			if (maze[tx][ty] != WALL) {
				ty -= my;
				break;
			}
			//铺路
			maze[tx][ty] = PATH;
			maze[tx][ty - hmy] = PATH;
			//成功生成路径，改变状态
			iam = true;
		}
	}
	//相同逻辑的镜像
	else {
		int hmx = mx / 2;
		for (int j = 0; j < maxStep; j++) {
			tx += mx;
			if (tx > endIndex || tx < 0) {
				tx -= mx;
				break;
			}
			if (maze[tx][ty] != WALL) {
				tx -= mx;
				break;
			}
			maze[tx][ty] = PATH;
			maze[tx - hmx][ty] = PATH;
			iam = true;
		}
	}
	if (tx != x || ty != y)
		makerQ.push({ tx, ty,dir });   
}
void newGame() {
	int V;
	std::cout << "游戏开始！\n请输入21~101的奇数决定迷宫规模：";
	F:
	std::cin >> V;
	if (V < 21 || V > 101) {
		std::cout << "超出范围，请重新输入！" << std::endl;
		goto F;
	}
	if (!(V % 2)) {
		V++;
		std::cout << "已将输入的偶数自动转换为稍大的奇数" << std::endl;
	}
	mazeBFS game(V);
	game.mazeRandMaker();
	game.showMaze();
	game.searchEnd();
}
int getRandomStep(int maxRandStep) {
	static std::random_device rd;
	static std::mt19937 gen(rd());
	std::uniform_int_distribution<int> stepRand(1, maxRandStep);
	return stepRand(gen);
}