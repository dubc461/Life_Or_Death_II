# 第三方声明

《生死之间 II：末日传说》及音乐归北京创意鹰翔科技发展有限公司及相关权利人所有。本补丁为非官方作品。

- [zlib / blast](https://github.com/madler/zlib/tree/master/contrib/blast) 的 `blast.c` 由 Mark Adler 编写。启动器将其修改并移植为 C# 解压模块 `PkwareDcl`。
- [FFmpeg](https://ffmpeg.org/) 9.1（x64、ARM64）采用 LGPL 2.1 或更高版本，见 `tools/ffmpeg.LICENSE.txt`。2026-12-30 修改了 `libavcodec/elbg.c` 以优化 Cinepak 编码。配套的 `ffmpeg-9.1-source.zip` 包含[上游源码](https://ffmpeg.org/releases/ffmpeg-9.1.tar.xz)、补丁和构建脚本。

FFmpeg is a trademark of Fabrice Bellard, originator of the FFmpeg project.

## 技术参考

- InstallShield 格式参考 [is3](https://github.com/wfr/is3)、[isextract](https://github.com/OmniBlade/isextract) 和 [unshield](https://github.com/twogood/unshield)。
- DirectDraw 兼容层参考 [cnc-ddraw](https://github.com/FunkyFr3sh/cnc-ddraw)、[DDrawCompat](https://github.com/narzoul/DDrawCompat) 和 [DxWrapper](https://github.com/elishacloud/dxwrapper)。
- 16 位安装程序兼容方案参考 [otvdm / winevdm](https://github.com/otya128/winevdm)。

## blast.c 许可原文

```text
Copyright (C) 2003, 2012, 2013 Mark Adler

This software is provided 'as-is', without any express or implied
warranty.  In no event will the author be held liable for any damages
arising from the use of this software.

Permission is granted to anyone to use this software for any purpose,
including commercial applications, and to alter it and redistribute it
freely, subject to the following restrictions:

1. The origin of this software must not be misrepresented; you must not
   claim that you wrote the original software. If you use this software
   in a product, an acknowledgment in the product documentation would be
   appreciated but is not required.
2. Altered source versions must be plainly marked as such, and must not be
   misrepresented as being the original software.
3. This notice may not be removed or altered from any source distribution.

Mark Adler    madler@alumni.caltech.edu
```
