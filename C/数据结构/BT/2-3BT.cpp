#include<stack>
#include<queue>
#include<utility>
#include<iostream>
#include"2-3BT.h"
using namespace std;
bool Tree::AddKey(int v) {
	if (root == nullptr) {
		Node* np = new Node;
		np->keys[0] = v;
		np->size = 1;
		root = np;
		return true;
	}
	stack<Node*> s;
	Node* curNode = root;
	int i = 0;
	while (!curNode->isLeaf) {
		for (i = 0; i < curNode->size; i++) {
			if (v < curNode->keys[i])break;
		}
		s.push(curNode);
		curNode = curNode->sons[i];
	}
	for (i = 0; i < curNode->size; i++) {
		if (v == curNode->keys[i])return false;
	}
	curNode->AddKey(v, nullptr);
	Node* f = nullptr;
	while (curNode->size == 3) {
		if (s.empty()) {
			Splite(nullptr, curNode);
			break;
		}
		else {
			f = s.top();
			s.pop();
			Splite(f, curNode);
			curNode = f;
		}
	}
	return true;
}
//添加关键字和新的右孩子，同时重新排序结点内部
void Node::AddKey(int v, Node* rightSon) {
	int i = 0, j = size;
	for (; i < size; i++) {
		if (v < keys[i]) {
			for (; j > i; j--) {
				keys[j] = keys[j - 1];
				sons[j + 1] = sons[j];
			}
			break;
		}
	}
	keys[i] = v;
	sons[i + 1] = rightSon;
	size++;
}
//分裂
bool Tree::Splite(Node* f,Node* cur) {
	if (cur->size < 3)return false;//防御性
	Node* rSon = new Node;
	rSon->keys[0] = cur->keys[2];
	rSon->size = 1;
	if (!cur->isLeaf) {
		rSon->isLeaf = false;
		rSon->sons[0] = cur->sons[2];
		rSon->sons[1] = cur->sons[3];
		cur->sons[2] = nullptr;
		cur->sons[3] = nullptr;
	}
	if(f!=nullptr)
		f->AddKey(cur->keys[1], rSon);
	else {
		Node* nRoot = new Node;
		nRoot->keys[0] = cur->keys[1];
		nRoot->sons[0] = cur;
		nRoot->sons[1] = rSon;
		nRoot->isLeaf = false;
		nRoot->size = 1;
		root = nRoot;
	}
	cur->size = 1;
	return true;
}
bool Tree::DelKey(int v) {
	if (root == nullptr)return false;
	stack<pair<Node*, int>> path;
	pair<Node*, int> path_dir = { nullptr,0 };
	Node* sp = root;
	int i = 0;
	//查找目标结点
	while (sp != nullptr) {
		if (v == sp->keys[i])break;
		if (v < sp->keys[i]) {
			path.emplace(sp, i);
			sp = sp->sons[i];
			i = 0;
			continue;
		}
		i++;
		if (i >= sp->size) {
			path.emplace(sp, i);
			sp = sp->sons[i];
			i = 0;
		}
	}
	//找到目标结点后，目标结点不入栈，直接进入第一轮处理

	//未找到目标结点，删除失败
	if (sp == nullptr)return false;
	//表示待删除键位置，以及左孩子位置
	int tLoc = i;
	//如果待删除键所在结点不是叶子，则找到左子树最大值所在键
	if (!sp->isLeaf) {
		Node* tp = sp;
		path.emplace(sp, tLoc);
		sp = sp->sons[tLoc];
		while (!sp->isLeaf) {
			path.emplace(sp, sp->size);
			sp = sp->sons[sp->size];
		}
		//替换内结点待删除键为左子树最大键
		tp->keys[tLoc] = sp->keys[sp->size - 1];
		sp->size--;
	}
	else {
		if (tLoc == 0 && sp->size == 2) {
			sp->keys[0] = sp->keys[1];
			sp->size--;
			return true;
		}
		else
			sp->size--;
	}
	
	//回溯部分
	Node* sonNode = nullptr;
	Node* broNode = nullptr;
	Node* faNode = nullptr;
	int dir = -1;
	int broDir;
	while (sp->size < 1) {
		int leftKey = -1;
		int rightKey = -1;
		if (!path.empty()) {
			path_dir = path.top();
			path.pop();
			faNode = path_dir.first;
			dir = path_dir.second;
		}
		else {
			delete sp;
			root = nullptr;
			return true;
		}
		if (dir > 0) {
			leftKey = faNode->sons[dir - 1]->size;
		}
		if (dir < faNode->size) {
			rightKey = faNode->sons[dir + 1]->size;
		}
		if (leftKey > rightKey) {
			broNode = faNode->sons[dir - 1];
			broDir = 0;
		}
		else {
			broNode = faNode->sons[dir + 1];
			broDir = 1;
		}
		if (broNode->size > 1) {//借
			if (broDir == 0) {
				sp->keys[0] = faNode->keys[dir - 1];
				faNode->keys[dir - 1] = broNode->keys[1];
				sp->size++;
				broNode->size--;
				if (!sp->isLeaf) {
					sp->sons[1] = sp->sons[0];
					sp->sons[0] = broNode->sons[2];
				}
			}
			else {
				//旋转
				sp->keys[0] = faNode->keys[dir];
				faNode->keys[dir] = broNode->keys[0];
				sp->size++;
				//更新兄弟结点键位置
				broNode->keys[0] = broNode->keys[1];
				broNode->size--;
				if (!sp->isLeaf) {
					sp->sons[1] = broNode->sons[0];
					broNode->sons[0] = broNode->sons[1];
					broNode->sons[1] = broNode->sons[2];
				}
			}
		}
		else {//合并
			if (broDir == 0) {
				broNode->keys[1] = faNode->keys[dir - 1];
				broNode->size++;
				faNode->size--;
				if (!broNode->isLeaf) {
					broNode->sons[2] = sp->sons[0];
				}
				delete sp;
				if (dir == 1 && faNode->size == 1) {
					faNode->keys[0] = faNode->keys[1];
					faNode->sons[1] = faNode->sons[2];
				}
			}
			else {
				//合并父亲和兄弟的键
				sp->keys[0] = faNode->keys[dir];
				sp->keys[1] = broNode->keys[0];
				sp->size += 2;
				faNode->size--;
				//非叶子，则移交兄弟的孩子
				if (!sp->isLeaf) {
					sp->sons[1] = broNode->sons[0];
					sp->sons[2] = broNode->sons[1];
				}
				delete broNode;
				//更新父亲结点键孩子的位置
				if (dir == 0 && faNode->size == 1) {
					faNode->keys[0] = faNode->keys[1];
					faNode->sons[1] = faNode->sons[2];
				}
			}
		}
		if (path.empty()) {
			if (faNode->size == 0) {
				delete root;
				if (broDir == 0)
					root = broNode;
				else
					root = sp;
			}
			return true;
		}
		sp = faNode;
	}
	return true;
}
bool Tree::Show() {
	if (root == nullptr)return false;
	queue<Node*> q;
	Node* sp = root;
	int i = 0;
	int curNum = 1;
	int nextNum = 0;
	int size = 0;
	q.push(sp);
	while (!q.empty()) {
		sp = q.front();
		q.pop();
		curNum--;
		size = sp->size;
		if (!sp->isLeaf) {
			for (i = 0; i <= size; i++) {
				q.push(sp->sons[i]);
				nextNum++;
			}
		}
		cout << '[';
		for (i = 0; i < size; i++) {
			cout << sp->keys[i];
			if (i != size - 1) {
				cout << ',';
			}
		}
		cout << ']';
		if (curNum == 0) {
			curNum = nextNum;
			nextNum = 0;
			cout << endl;
		}
		else {
			cout << ' ';
		}
	}
}
Tree::~Tree() {
	if (root == nullptr)return;
	queue<Node*> q;
	Node* sp = root;
	int i = 0;
	q.push(sp);
	while (!q.empty()) {
		sp = q.front();
		q.pop();
		if (!sp->isLeaf) {
			for (i = 0; i <= sp->size; i++) {
				q.push(sp->sons[i]);
			}
		}
		delete sp;
	}
}