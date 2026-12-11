#include<vector>
#include<utility>
#include<stack>
#include<queue>
using namespace std;
void ShellSort(vector<int>& v) {
	int gap = v.size() / 2;
	int max = v.size() - 1;
	int head, tail;
	int lastTeam;
	int insertNum;
	int i = 0;
	for (; gap > 0; gap /= 2) {
		lastTeam = gap - 1;//每一趟排序的最后一组组号
		for (head = 0; head <= lastTeam; head++) {
			tail = head + gap;
			for (; tail <= max; tail += gap) {//max-gap约束该组的最后一个元素下标
				insertNum = v[tail];
				for (i = tail - gap; i >= head && insertNum < v[i]; i -= gap) {
					v[i + gap] = v[i];
				}
				v[i + gap] = insertNum;
			}
		}
	}
}
void QSort(vector<int>& v) {
	int size = v.size();
	if (size <= 1)return;
	stack<pair<int, int>> s;
	pair<int, int>curTeam;
	int head, tail;
	int value;
	s.emplace(0, size - 1);
	while (!s.empty()) {
		curTeam = s.top();
		s.pop();
		head = curTeam.first;
		tail = curTeam.second;
		value = v[head];
		while (head != tail) {
			while (head != tail) {
				if (v[tail] < value) {
					v[head] = v[tail];
					head++;
					break;
				}
				tail--;
			}
			while (head != tail) {
				if (v[head] > value) {
					v[tail] = v[head];
					tail--;
					break;
				}
				head++;
			}
		}
		v[tail] = value;
		if (tail - 1 > curTeam.first) {
			s.emplace(curTeam.first, tail - 1);
		}
		if (tail + 1 < curTeam.second) {
			s.emplace(tail + 1, curTeam.second);
		}
	}
}
void RadixSort(vector<int>& v) {
	int size = v.size();
	if (size <= 1)return;
	int i = 0;
	int max = v[0];
	int min = v[0];
	for (i = 0; i < size; i++) {
		if (max < v[i]) {
			max = v[i];
		}
		if (min > v[i]) {
			min = v[i];
		}
	}
	if (min < 0)min = -min;
	for (i = 0; i < size; i++) {
		v[i] += min;
	}
	max += min;
	int cycles = 0;
	while (max != 0) {
		max /= 10;
		cycles++;
	}
	if (cycles == 0) {
		for (i = 0; i < size; i++) {
			v[i] += min;
		}
		return;
	}

	int currentTimes[10] = { 0 };
	int nextTimes[10] = { 0 };
	queue<int> qs[10];
	int divLevel = 1;//计算位数的可变值
	int digit;
	for (int currentCycle = 0; currentCycle < cycles; currentCycle++) {
		int tempValue;
		if (currentCycle == 0) {
			for (i = 0; i < size; i++) {
				digit = v[i] % 10;
				qs[digit].push(v[i]);
				currentTimes[digit]++;
			}
		}
		else {
			for (i = 0; i < 10; i++) {
				nextTimes[i] = 0;
			}
			for (i = 0; i < 10;) {
				if (currentTimes[i] > 0) {
					tempValue = qs[i].front();
					qs[i].pop();
					currentTimes[i]--;

					digit = (tempValue / divLevel) % 10;
					qs[digit].push(tempValue);
					nextTimes[digit]++;
				}
				else
					i++;
			}
			for (i = 0; i < 10; i++) {
				currentTimes[i] = nextTimes[i];
			}
		}
		divLevel *= 10;
	}
	digit = 0;//现在表示当前出队的位数
	for (i = 0; i < size; i++) {
		while (qs[digit].empty())digit++;
		v[i] = qs[digit].front();
		v[i] -= min;
		qs[digit].pop();
	}
}