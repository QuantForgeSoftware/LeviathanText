// Independent unit-cost Levenshtein distance over explicit Unicode codepoint ids.
// Input: pairs of lines, each line a space-separated list of decimal codepoints.
// Prints one distance per pair, in input order.
#include <algorithm>
#include <iostream>
#include <sstream>
#include <string>
#include <vector>

int main() {
    std::ios::sync_with_stdio(false);
    std::cin.tie(nullptr);
    std::string line;
    while (std::getline(std::cin, line)) {
        std::string other;
        if (!std::getline(std::cin, other)) return 2;
        std::vector<int> a, b;
        auto parse = [](const std::string &s, std::vector<int> &out) {
            std::istringstream in(s);
            int value;
            while (in >> value) out.push_back(value);
        };
        parse(line, a);
        parse(other, b);
        if (a.size() < b.size()) std::swap(a, b);
        const size_t m = a.size(), n = b.size();
        std::vector<int> previous(n + 1), current(n + 1);
        for (size_t j = 0; j <= n; ++j) previous[j] = static_cast<int>(j);
        for (size_t i = 1; i <= m; ++i) {
            current[0] = static_cast<int>(i);
            for (size_t j = 1; j <= n; ++j) {
                int del = previous[j] + 1;
                int ins = current[j - 1] + 1;
                int sub = previous[j - 1] + (a[i - 1] != b[j - 1] ? 1 : 0);
                current[j] = std::min({del, ins, sub});
            }
            previous.swap(current);
        }
        std::cout << previous[n] << '\n';
    }
    return 0;
}
